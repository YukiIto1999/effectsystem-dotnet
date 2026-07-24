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
        var diagnostics = await RunAnalyzer("""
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
            """);

        await AssertIds(
            diagnostics,
            "EFFSYS001", "EFFSYS001", "EFFSYS001", "EFFSYS001",
            "EFFSYS001", "EFFSYS001", "EFFSYS001", "EFFSYS001");
    }

    /// <summary>非決定的な mixed-type member に対する EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_denies_all_createversion7_overloads_and_cwd_dependent_path_members()
    {
        // §41 DX 追補: CreateVersion7 は全 overload(採番+暗号 RNG)を deny(旧 Parameters.Length==0 guard を撤去)。
        // Path は GetRandomFileName/GetTempPath(採番)と GetFullPath(1引数=CWD 依存)を deny へ拡張。純粋な文字列操作
        // (GetExtension/Combine)と2引数 GetFullPath(基準明示ゆえ CWD 非依存)は非発火。床が閉性を担うゆえ DX のみ。
        var diagnostics = await RunAnalyzer("""
            namespace Probe.Domain;

            internal static class PrimitiveEffects
            {
                internal static System.Guid V7Default() => System.Guid.CreateVersion7();
                internal static System.Guid V7Stamped() =>
                    System.Guid.CreateVersion7(System.DateTimeOffset.UnixEpoch);
                internal static string RandomName() => System.IO.Path.GetRandomFileName();
                internal static string TempPath() => System.IO.Path.GetTempPath();
                internal static string FullPath(string path) => System.IO.Path.GetFullPath(path);

                internal static string Extension(string path) => System.IO.Path.GetExtension(path);
                internal static string FullPathRelativeToBase(string path, string basePath) =>
                    System.IO.Path.GetFullPath(path, basePath);
                internal static string Combine(string a, string b) => System.IO.Path.Combine(a, b);
            }
            """);

        await AssertIds(
            diagnostics,
            "EFFSYS001", "EFFSYS001", "EFFSYS001", "EFFSYS001", "EFFSYS001");
    }

    /// <summary>mixed type の無害 member に対する EFFSYS001 非発火</summary>
    [Test]
    public async Task Effsys001_does_not_fire_on_floor_listed_benign_mixed_type_members()
    {
        // §41 P1-b 整合 pin: 閉世界台帳 floor が benign と掲載する混在型 member(DateTime/DateTimeOffset/Guid/Path/
        // Type/CultureInfo の値演算・比較・整形・parse)に EFFSYS001 overlay は非発火である(床 allow ∩ overlay
        // deny = ∅)。掲載 member を invoke する純粋核 probe で EFFSYS001=0 を assert する。
        var diagnostics = await RunAnalyzer("""
            using System;
            using System.Globalization;

            namespace Probe.Domain;

            internal static class BenignMixedTypeMembers
            {
                internal static int Days() => DateTime.DaysInMonth(2026, 7);

                internal static bool DateOffsetOps(DateTimeOffset a, DateTimeOffset b) =>
                    a < b && a <= b && a > b && a >= b && a.Equals(b) &&
                    a.AddYears(1) > DateTimeOffset.MinValue && (a + (a - b)) >= b;
                internal static string DateOffsetText(DateTimeOffset a) =>
                    a.ToUniversalTime().ToString(CultureInfo.InvariantCulture);
                internal static DateTimeOffset FromUnix(long seconds) => DateTimeOffset.FromUnixTimeSeconds(seconds);
                internal static bool TryDate(string text) => DateTimeOffset.TryParse(text, out _);
                internal static DateTime Utc(DateTimeOffset a) => a.UtcDateTime;

                internal static Guid EmptyGuid() => Guid.Empty;
                internal static Guid FromBytes(byte[] bytes) => new Guid(bytes);
                internal static byte[] Bytes(Guid g) => g.ToByteArray();
                internal static string GuidText(Guid g) => g.ToString();
                internal static bool TryGuid(string text) => Guid.TryParse(text, out _);
                internal static bool TryGuidExact(string text) => Guid.TryParseExact(text, "N", out _);
                internal static bool GuidEquals(Guid a, Guid b) => a == b;

                internal static string PathCombine(string a, string b) => System.IO.Path.Combine(a, b);
                internal static string PathExtension(string p) => System.IO.Path.GetExtension(p);
                internal static bool PathRooted(string p) => System.IO.Path.IsPathRooted(p);

                internal static bool TypeEquals() => typeof(string) == typeof(int);
            }
            """);

        await Assert.That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS001")).IsEqualTo(0);
    }
}
