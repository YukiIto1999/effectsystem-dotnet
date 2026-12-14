using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>分岐を通る要求定義の flow 追跡</summary>
public sealed class Effsys003FlowTests
{
    /// <summary>合流点へ到達する全分岐の要求型定義追跡</summary>
    [Test]
    public async Task Effsys003_tracks_all_reaching_requirement_definitions_across_branches()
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
                internal static Effect<TRequirements, string, int> Conditional<TRequirements>(bool flag)
                    where TRequirements : IRequireClock
                {
                    dynamic hidden;
                    if (flag)
                        hidden = Effects.Id<BothEnvironment>();
                    else
                        hidden = Effects.Clock<TRequirements>();
                    return Effects.Clock<TRequirements>().Bind<int>(_ => hidden);
                }

                internal static Effect<TRequirements, string, int> SafeConditional<TRequirements>(bool flag)
                    where TRequirements : IRequireClock
                {
                    dynamic hidden = Effects.Id<BothEnvironment>();
                    if (flag)
                        hidden = Effects.Clock<TRequirements>();
                    else
                        hidden = Effects.Clock<TRequirements>();
                    return Effects.Clock<TRequirements>().Bind<int>(_ => hidden);
                }

                internal static Effect<TRequirements, string, int> NestedAssignmentDoesNotReach<TRequirements>()
                    where TRequirements : IRequireClock
                {
                    dynamic hidden = Effects.Clock<TRequirements>();
                    System.Action unused = () => hidden = Effects.Id<BothEnvironment>();
                    return Effects.Clock<TRequirements>().Bind<int>(_ => hidden);
                }
            }
            """
        );

        await AssertCounts(diagnostics, ("EFFSYS003", 1), ("EFFSYS009", 10));
        var inclusion = diagnostics.Single(diagnostic => diagnostic.Id == "EFFSYS003");
        await Assert
            .That(inclusion.Location.GetLineSpan().StartLinePosition.Line + 1)
            .IsEqualTo(28);
    }

    /// <summary>return 済み分岐の要求型定義除外</summary>
    [Test]
    public async Task Effsys003_excludes_definitions_on_terminated_branches()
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
                    dynamic hidden = Effects.Clock<TRequirements>();
                    if (flag)
                    {
                        hidden = Effects.Id<BothEnvironment>();
                        return Effects.Clock<TRequirements>();
                    }

                    return Effects.Clock<TRequirements>().Bind<int>(_ => hidden);
                }
            }
            """
        );

        await AssertCounts(diagnostics, ("EFFSYS009", 3));
    }
}
