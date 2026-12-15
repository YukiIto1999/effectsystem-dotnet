using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys009;

/// <summary>Effect 型消去からの復元診断</summary>
public sealed class Effsys009ErasureTests
{
    /// <summary>純粋核の Effect 型消去境界に対する EFFSYS009 発火</summary>
    [Test]
    public async Task Effsys009_detects_explicit_and_implicit_effect_erasure_and_recovery_in_pure_layers()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal static class UnsafeEffectCasts
            {
                internal static object Erase(Effect<NoRequirements, string, int> effect) =>
                    (object)effect;

                internal static object ImplicitErase(Effect<NoRequirements, string, int> effect) =>
                    effect;

                internal static dynamic ImplicitDynamicErase(Effect<NoRequirements, string, int> effect) =>
                    effect;

                internal static Effect<NoRequirements, string, int> Recover(object hidden) =>
                    (Effect<NoRequirements, string, int>)hidden;

                internal static Effect<NoRequirements, string, int> Launder(
                    Effect<NoRequirements, string, int> effect) =>
                    (Effect<NoRequirements, string, int>)(dynamic)effect;

                internal static System.ValueType BoxAsValueType(
                    Effect<NoRequirements, string, int> effect) =>
                    effect;

                internal static Effect<NoRequirements, string, int> RecoverFromValueType(
                    System.ValueType hidden) =>
                    (Effect<NoRequirements, string, int>)hidden;
            }
            """
        );

        await AssertIds(
            diagnostics,
            "EFFSYS009",
            "EFFSYS009",
            "EFFSYS009",
            "EFFSYS009",
            "EFFSYS009",
            "EFFSYS009",
            "EFFSYS009",
            "EFFSYS009"
        );

        foreach (
            var descriptor in diagnostics
                .Where(candidate => candidate.Id == "EFFSYS009")
                .Select(diagnostic => diagnostic.Descriptor)
        )
        {
            await Assert.That(descriptor.Category).IsEqualTo("Effect.EarlyWarning");
            await Assert
                .That(descriptor.Title.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .Contains("早期警告");
        }
    }

    /// <summary>Effect 型を保つ変換に対する EFFSYS009 非発火</summary>
    [Test]
    public async Task Effsys009_allows_type_safe_effect_usage_and_adapter_layer_casts()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Application
            {
                internal static class TypeSafeEffects
                {
                    internal static Effect<NoRequirements, string, int> Build() =>
                        new EffectContext<NoRequirements, string>().Sync(() => 1);

                    internal static Effect<NoRequirements, string, int> Bind(
                        Effect<NoRequirements, string, int> effect) =>
                        effect.Bind(value => new EffectContext<NoRequirements, string>().Sync(() => value + 1));

                    internal static Effect<NoRequirements, string, int>? LiftNullable(
                        Effect<NoRequirements, string, int> effect) =>
                        effect;

                    internal static Effect<NoRequirements, string, int> ThrowWithoutErasure(bool fail) =>
                        fail
                            ? throw new System.InvalidOperationException()
                            : Build();
                }
            }

            namespace Probe.Infrastructure
            {
                internal static class AdapterCasts
                {
                    internal static object Erase(Effect<NoRequirements, string, int> effect) =>
                        (object)effect;
                }
            }
            """
        );

        await AssertIds(diagnostics);
    }
}
