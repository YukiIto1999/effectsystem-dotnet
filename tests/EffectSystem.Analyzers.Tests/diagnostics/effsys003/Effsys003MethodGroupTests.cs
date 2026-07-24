using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>Bind method group の要求追跡</summary>
public sealed class Effsys003MethodGroupTests
{
    private const string BindMethodGroupProbeSource =
        """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IRequireClock : IEffectRequirements;

            internal interface IRequireIdMint : IEffectRequirements;

            internal sealed class BothEnvironment : IRequireClock, IRequireIdMint;

            internal static class Effects
            {
                internal static Effect<TRequirements, string, int> Clock<TRequirements>()
                    where TRequirements : IRequireClock => new Effect<TRequirements, string, int>(true);

                internal static Effect<TRequirements, string, int> Id<TRequirements>()
                    where TRequirements : IRequireIdMint => new Effect<TRequirements, string, int>(true);
            }

            internal static class Composition
            {
                internal static Effect<TRequirements, string, int> BindThroughObject<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Effects.Clock<TRequirements>().Bind(LaunderBind<TRequirements>);

                internal static Effect<TRequirements, string, int> SelectManyThroughDynamic<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Effects.Clock<TRequirements>().SelectMany(
                        LaunderSelectMany<TRequirements>,
                        (_, value) => value);

                internal static Effect<TRequirements, string, int> CompatibleGroups<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Effects.Clock<TRequirements>()
                        .Bind(SameRequirements<TRequirements>)
                        .SelectMany(SameRequirements<TRequirements>, (_, value) => value);

                internal static Effect<TRequirements, string, Effect<TRequirements, string, int>> ProjectGroup<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Effects.Clock<TRequirements>().SelectMany(
                        SameRequirements<TRequirements>,
                        LaunderProject<TRequirements>);

                private static Effect<TRequirements, string, int> LaunderBind<TRequirements>(int _)
                    where TRequirements : IRequireClock =>
                    (Effect<TRequirements, string, int>)(object)Effects.Id<BothEnvironment>();

                private static Effect<TRequirements, string, int> LaunderSelectMany<TRequirements>(int _)
                    where TRequirements : IRequireClock
                {
                    dynamic hidden = Effects.Id<BothEnvironment>();
                    return hidden;
                }

                private static Effect<TRequirements, string, int> SameRequirements<TRequirements>(int _)
                    where TRequirements : IRequireClock =>
                    Effects.Clock<TRequirements>();

                private static Effect<TRequirements, string, int> LaunderProject<TRequirements>(int _, int __)
                    where TRequirements : IRequireClock =>
                    (Effect<TRequirements, string, int>)(object)Effects.Id<BothEnvironment>();
            }
            """;

    /// <summary>Bind method group 本体に対する要求型適合判定</summary>
    [Test]
    public async Task Effsys003_analyzes_bind_method_group_bodies_and_ignores_compatible_or_project_groups()
    {
        var diagnostics = await RunAnalyzer(BindMethodGroupProbeSource);

        await AssertCounts(diagnostics, ("EFFSYS003", 2), ("EFFSYS009", 6));
    }

    /// <summary>method group 参照先から到達する要求型追跡の不動点</summary>
    [Test]
    public async Task Effsys003_reaches_a_fixed_point_across_method_group_callees_and_property_getters()
    {
        var diagnostics = await RunAnalyzer("""
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal interface IRequireClock : IEffectRequirements;

            internal interface IRequireIdMint : IEffectRequirements;

            internal sealed class BothEnvironment : IRequireClock, IRequireIdMint;

            internal static class Effects
            {
                internal static Effect<TRequirements, string, int> Clock<TRequirements>()
                    where TRequirements : IRequireClock => new Effect<TRequirements, string, int>(true);

                internal static Effect<TRequirements, string, int> Id<TRequirements>()
                    where TRequirements : IRequireIdMint => new Effect<TRequirements, string, int>(true);
            }

            internal static class Composition
            {
                internal static Effect<IRequireClock, string, int> Launder() =>
                    Effects.Clock<IRequireClock>().Bind(Callback);

                internal static Effect<IRequireClock, string, int> SafeCycle() =>
                    Effects.Clock<IRequireClock>().Bind(SafeCallback);

                private static Effect<IRequireClock, string, int> Callback(int _) => First();

                private static Effect<IRequireClock, string, int> First() => Second();

                private static Effect<IRequireClock, string, int> Second() => Hidden;

                private static Effect<IRequireClock, string, int> Hidden =>
                    (Effect<IRequireClock, string, int>)(object)Effects.Id<BothEnvironment>();

                private static Effect<IRequireClock, string, int> SafeCallback(int _) => SafeA();

                private static Effect<IRequireClock, string, int> SafeA() => SafeB();

                private static Effect<IRequireClock, string, int> SafeB() => SafeA();
            }
            """);

        await AssertIds(diagnostics, "EFFSYS003");
    }
}
