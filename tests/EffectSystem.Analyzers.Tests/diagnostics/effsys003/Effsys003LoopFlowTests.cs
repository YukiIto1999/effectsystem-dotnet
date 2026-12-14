using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>反復経路を通る要求定義の flow 追跡</summary>
public sealed class Effsys003LoopFlowTests
{
    /// <summary>反復回数ゼロの経路を含む要求型定義追跡</summary>
    [Test]
    public async Task Effsys003_preserves_the_zero_iteration_loop_path()
    {
        var diagnostics = await RunAnalyzer(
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
                internal static Effect<TRequirements, string, int> Compose<TRequirements>(bool flag)
                    where TRequirements : IRequireClock
                {
                    dynamic hidden = Effects.Id<BothEnvironment>();
                    while (flag)
                        hidden = Effects.Clock<TRequirements>();
                    return Effects.Clock<TRequirements>().Bind<int>(_ => hidden);
                }
            }
            """
        );

        await AssertCounts(diagnostics, ("EFFSYS003", 1), ("EFFSYS009", 3));
    }

    /// <summary>switch case 合流点の要求型定義追跡</summary>
    [Test]
    public async Task Effsys003_merges_switch_cases_as_alternative_paths()
    {
        var diagnostics = await RunAnalyzer(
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
                internal static Effect<TRequirements, string, int> Compose<TRequirements>(int choice)
                    where TRequirements : IRequireClock
                {
                    dynamic hidden = Effects.Clock<TRequirements>();
                    switch (choice)
                    {
                        case 1:
                            hidden = Effects.Id<BothEnvironment>();
                            break;
                        default:
                            hidden = Effects.Clock<TRequirements>();
                            break;
                    }

                    return Effects.Clock<TRequirements>().Bind<int>(_ => hidden);
                }
            }
            """
        );

        await AssertCounts(diagnostics, ("EFFSYS003", 1), ("EFFSYS009", 4));
    }

    /// <summary>反復回数ゼロでも到達する initializer の要求型追跡</summary>
    [Test]
    public async Task Effsys003_applies_for_initializers_before_the_zero_iteration_path()
    {
        var diagnostics = await RunAnalyzer(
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
                internal static Effect<TRequirements, string, int> Compose<TRequirements>(bool flag)
                    where TRequirements : IRequireClock
                {
                    dynamic hidden = Effects.Id<BothEnvironment>();
                    for (hidden = Effects.Clock<TRequirements>(); flag; flag = false)
                    {
                    }

                    return Effects.Clock<TRequirements>().Bind<int>(_ => hidden);
                }
            }
            """
        );

        await AssertCounts(diagnostics, ("EFFSYS009", 3));
    }
}
