using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys008;

/// <summary>generic zero 初期化の未構築 Effect 診断</summary>
public sealed class Effsys008GenericDetectionTests
{
    /// <summary>同一 compilation の generic default Effect 実体化診断</summary>
    [Test]
    public async Task Effsys008_detects_same_compilation_generic_default_instantiation_for_effect()
    {
        var diagnostics = await RunAnalyzer("""
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal static class GenericDefaults
            {
                internal static Effect<NoRequirements, string, int> Create() =>
                    Default<Effect<NoRequirements, string, int>>();

                internal static Effect<NoRequirements, string, int> CreateConditionally(bool useDefault) =>
                    MaybeDefault(useDefault, new Effect<NoRequirements, string, int>(true));

                internal static Effect<NoRequirements, string, int> CreateFromSwitch(int choice) =>
                    SwitchDefault(choice, new Effect<NoRequirements, string, int>(true));

                internal static Effect<NoRequirements, string, int> CreateFromProperty() =>
                    Defaults<Effect<NoRequirements, string, int>>.Value;

                internal static Effect<NoRequirements, string, int> PassThrough(
                    Effect<NoRequirements, string, int> effect) => Identity(effect);

                internal static Effect<NoRequirements, string, int> PassThroughSafeDefault(
                    Effect<NoRequirements, string, int> effect) => SafeDefault(effect);

                private static T Default<T>() => default!;

                private static T MaybeDefault<T>(bool useDefault, T value) =>
                    useDefault ? default! : value;

                private static T SwitchDefault<T>(int choice, T value) => choice switch
                {
                    0 => default!,
                    _ => value,
                };

                private static T Identity<T>(T value) => value;

                private static T SafeDefault<T>(T value)
                {
                    _ = default(T);
                    return value;
                }

                private static class Defaults<T>
                {
                    internal static T Value => default!;
                }
            }
            """);

        await AssertIds(diagnostics, "EFFSYS008", "EFFSYS008", "EFFSYS008", "EFFSYS008");
    }

    private const string GenericZeroInitializationProbeSource =
        """
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal static class GenericZeroInitialization
            {
                internal static Effect<NoRequirements, string, int> FromDefault() =>
                    Default<Effect<NoRequirements, string, int>>();

                internal static Effect<NoRequirements, string, int> FromNew() =>
                    New<Effect<NoRequirements, string, int>>();

                internal static Effect<NoRequirements, string, int> FromLocal() =>
                    Local<Effect<NoRequirements, string, int>>();

                internal static Effect<NoRequirements, string, int> FromArray() =>
                    Array<Effect<NoRequirements, string, int>>();

                internal static Effect<NoRequirements, string, int> FromField() =>
                    Field<Effect<NoRequirements, string, int>>();

                internal static Effect<NoRequirements, string, int> FromConcreteField() =>
                    new Storage<Effect<NoRequirements, string, int>>().Value;

                private static T Default<T>() => default(T)!;

                private static T New<T>() where T : new() => new T();

                private static T Local<T>()
                {
                    T value = default!;
                    return value;
                }

                private static T Array<T>() => (new T[1])[0];

                private static T Field<T>() => new Storage<T>().Value;

                private sealed class Storage<T>
                {
                    internal T Value;
                }
            }
            """;

    /// <summary>同一 compilation の generic zero 初期化 Effect 診断</summary>
    [Test]
    public async Task Effsys008_detects_same_compilation_generic_zero_initialization_for_effect()
    {
        var diagnostics = await RunAnalyzer(GenericZeroInitializationProbeSource);

        await AssertIds(
            diagnostics,
            "EFFSYS008", "EFFSYS008", "EFFSYS008", "EFFSYS008", "EFFSYS008", "EFFSYS008");

        var expectedSyntax = new[]
        {
            "Default<Effect<NoRequirements, string, int>>()",
            "New<Effect<NoRequirements, string, int>>()",
            "Local<Effect<NoRequirements, string, int>>()",
            "Array<Effect<NoRequirements, string, int>>()",
            "Field<Effect<NoRequirements, string, int>>()",
            "new Storage<Effect<NoRequirements, string, int>>().Value",
        };
        for (var index = 0; index < expectedSyntax.Length; index++)
        {
            var source = await DiagnosticSourceAsync(
                diagnostics[index],
                CancellationToken.None);
            await Assert.That(source)
                .IsEqualTo(expectedSyntax[index]);
        }
    }
}
