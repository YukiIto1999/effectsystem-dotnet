using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>非決定的 API の原始効果診断</summary>
public sealed class Effsys001NondeterminismTests
{
    /// <summary>非決定的 API 呼出しに対する EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_time_random_and_id_primitive_effects()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal static class PrimitiveEffects
            {
                internal static System.DateTimeOffset Now() => System.DateTimeOffset.UtcNow;
                internal static System.Guid Mint() => System.Guid.NewGuid();
                internal static System.Random Random() => new System.Random();
                internal static int Next(System.Random random) => random.Next();
                internal static float NextSingle(System.Random random) => random.NextSingle();
                internal static int[] GetItems(System.Random random) => random.GetItems(new[] { 1, 2 }, 1);
                internal static string GetString(System.Random random) => random.GetString("abc", 4);
                internal static string GetHexString(System.Random random) => random.GetHexString(4);
            }
            """
        );

        await AssertIds(
            diagnostics,
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001"
        );
    }

    /// <summary>非決定的として掲げた時刻、乱数、待機、timer の全 member への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_nondeterministic_member()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal static class NondeterministicMembers
            {
                internal static void Methods(
                    System.Random random,
                    System.TimeProvider clock,
                    System.Threading.ITimer timer,
                    System.Span<byte> bytes,
                    int[] items)
                {
                    _ = System.Guid.NewGuid();
                    _ = System.Guid.CreateVersion7();
                    random.NextBytes(bytes);
                    _ = random.NextDouble();
                    _ = random.NextInt64();
                    random.Shuffle(items);
                    System.Security.Cryptography.RandomNumberGenerator.Fill(bytes);
                    _ = System.Security.Cryptography.RandomNumberGenerator.GetBytes(4);
                    _ = System.Security.Cryptography.RandomNumberGenerator.GetHexString(4);
                    _ = System.Security.Cryptography.RandomNumberGenerator.GetInt32(4);
                    _ = System.Security.Cryptography.RandomNumberGenerator.GetItems<int>(items, 1);
                    _ = System.Security.Cryptography.RandomNumberGenerator.GetString("abc", 4);
                    System.Security.Cryptography.RandomNumberGenerator.Shuffle<int>(items);
                    _ = System.Threading.Tasks.Task.Delay(1);
                    System.Threading.Thread.Sleep(1);
                    _ = clock.GetElapsedTime(0L);
                    _ = clock.GetLocalNow();
                    _ = clock.GetTimestamp();
                    _ = clock.GetUtcNow();
                    _ = clock.CreateTimer(Ignore, null, System.TimeSpan.Zero, System.TimeSpan.Zero);
                    _ = timer.Change(System.TimeSpan.Zero, System.TimeSpan.Zero);
                }

                internal static void Properties()
                {
                    _ = System.DateTime.Now;
                    _ = System.DateTime.UtcNow;
                    _ = System.DateTime.Today;
                    _ = System.DateTimeOffset.Now;
                    _ = System.DateTimeOffset.UtcNow;
                    _ = System.Random.Shared;
                    _ = System.TimeProvider.System;
                }

                internal static void Constructions()
                {
                    _ = new System.Random();
                    _ = new System.Threading.Timer(Ignore);
                    _ = new System.Threading.PeriodicTimer(System.TimeSpan.FromSeconds(1));
                    _ = new System.Timers.Timer();
                }

                private static void Ignore(object? state) { }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 21 + 7 + 4).ToArray());
    }

    /// <summary>掲げた member 名でも別の型の member への EFFSYS001 非発火</summary>
    [Test]
    public async Task Effsys001_requires_the_listed_type_for_nondeterministic_member_names()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal sealed class Lookalike
            {
                internal void NewGuid() { }
                internal void CreateVersion7() { }
                internal void Next() { }
                internal void Fill() { }
                internal void Delay() { }
                internal void Sleep() { }
                internal void GetLocalNow() { }
                internal void Change() { }
            }

            internal static class LookalikeMembers
            {
                internal static void Use(Lookalike lookalike)
                {
                    lookalike.NewGuid();
                    lookalike.CreateVersion7();
                    lookalike.Next();
                    lookalike.Fill();
                    lookalike.Delay();
                    lookalike.Sleep();
                    lookalike.GetLocalNow();
                    lookalike.Change();
                    _ = System.Threading.Tasks.Task.FromResult(1);
                    _ = System.Guid.Empty;
                }
            }
            """
        );

        await AssertIds(diagnostics);
    }
}
