using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys008;

/// <summary>未構築 Effect 値の診断</summary>
public sealed class Effsys008ConstructionTests
{
    private const string UnconstructedEffectProbeSource =
        """
            using EffectSystem.Domain;

            namespace Probe.Domain
            {
                internal static class DomainDefaults
                {
                    internal static Effect<NoRequirements, string, int> Explicit() =>
                        default(Effect<NoRequirements, string, int>);

                    internal static Effect<NoRequirements, string, int> Literal() => default;

                    internal static Effect<NoRequirements, string, int> Parameterless() =>
                        new Effect<NoRequirements, string, int>();

                    internal static Effect<NoRequirements, string, int> TargetTyped() => new();
                }
            }

            namespace Probe.Infrastructure
            {
                internal static class InfrastructureDefaults
                {
                    internal static Effect<NoRequirements, string, int>[] Array(int length) =>
                        new Effect<NoRequirements, string, int>[length];

                    internal static Effect<NoRequirements, string, int>[] FixedArray() =>
                        new Effect<NoRequirements, string, int>[1];
                }
            }

            namespace Probe.Composition
            {
                internal static class CompositionDefaults
                {
                    internal static Effect<NoRequirements, string, int> Literal()
                    {
                        Effect<NoRequirements, string, int> effect = default;
                        return effect;
                    }
                }
            }
            """;

    /// <summary>全 layer の未構築 Effect 式に対する EFFSYS008 発火</summary>
    [Test]
    public async Task Effsys008_detects_unconstructed_effect_values_in_every_layer()
    {
        var diagnostics = await RunAnalyzer(UnconstructedEffectProbeSource);

        await AssertIds(
            diagnostics,
            "EFFSYS008", "EFFSYS008", "EFFSYS008", "EFFSYS008", "EFFSYS008", "EFFSYS008", "EFFSYS008");

        var expectedSyntax = new[]
        {
            "default(Effect<NoRequirements, string, int>)",
            "default",
            "new Effect<NoRequirements, string, int>()",
            "new()",
            "new Effect<NoRequirements, string, int>[length]",
            "new Effect<NoRequirements, string, int>[1]",
            "default",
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

    /// <summary>構築済み Effect 値に対する EFFSYS008 非発火</summary>
    [Test]
    public async Task Effsys008_ignores_nullable_empty_array_fully_initialized_array_and_constructed_effects()
    {
        var diagnostics = await RunAnalyzer("""
            namespace EffectSystem.Domain
            {
                public readonly struct EffectExit<TFailure, TValue>;

                internal static class Container
                {
                    internal readonly struct Effect<TRequirements, TFailure, TValue>;
                }
            }

            namespace Other
            {
                internal readonly struct Effect<TRequirements, TFailure, TValue>;
            }

            namespace Probe.Domain
            {
                using EffectSystem.Domain;

                internal static class ConstructedEffects
                {
                    internal static Effect<NoRequirements, string, int>? Nullable() => default;

                    internal static Effect<NoRequirements, string, int> Factory() =>
                        new EffectContext<NoRequirements, string>().Sync(() => 1);

                    internal static Effect<NoRequirements, string, int> ExplicitConstructor() => new(true);

                    internal static Effect<NoRequirements, string, int>[] EmptyArray() =>
                        new Effect<NoRequirements, string, int>[0];

                    internal static Effect<NoRequirements, string, int>[] InitializedArray() =>
                        new Effect<NoRequirements, string, int>[1]
                        {
                            new Effect<NoRequirements, string, int>(true)
                        };

                    internal static EffectExit<string, int> Exit() => default;

                    internal static Other.Effect<NoRequirements, string, int> OtherEffect() => default;

                    internal static Container.Effect<NoRequirements, string, int> NestedEffect() => default;
                }
            }
            """);

        await AssertIds(diagnostics);
    }

    /// <summary>初期化子を欠く Effect storage に対する EFFSYS008 発火</summary>
    [Test]
    public async Task Effsys008_detects_uninitialized_effect_fields_and_auto_properties()
    {
        var diagnostics = await RunAnalyzer("""
            using EffectSystem.Domain;

            namespace Probe.Domain;

            internal sealed class EffectState
            {
                private Effect<NoRequirements, string, int> _field;

                internal Effect<NoRequirements, string, int> Property { get; }

                internal Effect<NoRequirements, string, int>? Nullable { get; }

                internal Effect<NoRequirements, string, int> InitializedField =
                    new Effect<NoRequirements, string, int>(true);

                internal Effect<NoRequirements, string, int> InitializedProperty { get; } =
                    new Effect<NoRequirements, string, int>(true);

                internal Effect<NoRequirements, string, int> Computed =>
                    new Effect<NoRequirements, string, int>(true);
            }
            """);

        await AssertIds(diagnostics, "EFFSYS008", "EFFSYS008");
    }
}
