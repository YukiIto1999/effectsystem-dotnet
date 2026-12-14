using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>Bind lambda からの要求追跡</summary>
public sealed class Effsys003LambdaTraversalTests
{
    /// <summary>Bind lambda から到達する要求型追跡の不動点</summary>
    [Test]
    public async Task Effsys003_reaches_a_fixed_point_from_bind_lambdas_into_helpers_and_getters()
    {
        var diagnostics = await RunAnalyzer(
            """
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
                    Effects.Clock<IRequireClock>().Bind(_ => First());

                internal static Effect<IRequireClock, string, int> Safe() =>
                    Effects.Clock<IRequireClock>().Bind(_ => SafeFirst());

                private static Effect<IRequireClock, string, int> First() => Second();

                private static Effect<IRequireClock, string, int> Second() => Hidden;

                private static Effect<IRequireClock, string, int> Hidden =>
                    (Effect<IRequireClock, string, int>)(object)Effects.Id<BothEnvironment>();

                private static Effect<IRequireClock, string, int> SafeFirst() => SafeSecond();

                private static Effect<IRequireClock, string, int> SafeSecond() =>
                    Effects.Clock<IRequireClock>();
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS003");
    }

    /// <summary>要求型を保つ helper cycle に対する EFFSYS003 非発火</summary>
    [Test]
    public async Task Effsys003_allows_safe_helper_cycles_reached_from_bind_lambdas()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal interface IRequireClock : IEffectRequirements;

            internal static class Composition
            {
                internal static Effect<IRequireClock, string, int> Safe() =>
                    new Effect<IRequireClock, string, int>(true).Bind(_ => First());

                private static Effect<IRequireClock, string, int> First() => Second();

                private static Effect<IRequireClock, string, int> Second() => First();
            }
            """
        );

        await AssertIds(diagnostics);
    }
}
