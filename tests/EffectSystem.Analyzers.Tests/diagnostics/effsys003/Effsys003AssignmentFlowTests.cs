using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>代入を通る要求定義の flow 追跡</summary>
public sealed class Effsys003AssignmentFlowTests
{
    private const string AssignmentFlowProbeSource =
        """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IRequireClock : IEffectRequirements;
            internal interface IRequireIdMint : IEffectRequirements;
            internal sealed class BothEnvironment : IRequireClock, IRequireIdMint;
            internal sealed class FirstClockEnvironment : IRequireClock;

            internal static class Effects
            {
                internal static Effect<TRequirements, string, int> Clock<TRequirements>()
                    where TRequirements : IRequireClock => new Effect<TRequirements, string, int>(true);

                internal static Effect<TRequirements, string, int> Id<TRequirements>()
                    where TRequirements : IRequireIdMint => new Effect<TRequirements, string, int>(true);
            }

            internal static class Composition
            {
                internal static Effect<TRequirements, string, int> ReturnedTypedLocal<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Effects.Clock<TRequirements>().Bind<int>(_ =>
                    {
                        Effect<TRequirements, string, int> laundered =
                            (Effect<TRequirements, string, int>)(object)Effects.Id<BothEnvironment>();
                        return laundered;
                    });

                internal static Effect<TRequirements, string, int> LatestDynamicAssignment<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Effects.Clock<TRequirements>().Bind<int>(_ =>
                    {
                        dynamic hidden = Effects.Clock<TRequirements>();
                        hidden = Effects.Id<BothEnvironment>();
                        return hidden;
                    });

                internal static Effect<TRequirements, string, int> LatestObjectAssignment<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Effects.Clock<TRequirements>().Bind(_ =>
                    {
                        object hidden = Effects.Clock<TRequirements>();
                        hidden = Effects.Id<BothEnvironment>();
                        return (Effect<TRequirements, string, int>)hidden;
                    });

                internal static Effect<TRequirements, string, int> SafeLatestDynamicAssignment<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Effects.Clock<TRequirements>().Bind<int>(_ =>
                    {
                        dynamic hidden = Effects.Id<BothEnvironment>();
                        hidden = Effects.Clock<TRequirements>();
                        return hidden;
                    });

                internal static Effect<TRequirements, string, int> SameCapabilitySet<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Effects.Clock<TRequirements>().Bind(_ =>
                        (Effect<TRequirements, string, int>)(object)Effects.Clock<FirstClockEnvironment>());
            }
            """;

    /// <summary>最新代入までの要求型消去値の到達解析</summary>
    [Test]
    public async Task Effsys003_tracks_erased_requirements_through_returned_locals_and_latest_assignments()
    {
        var diagnostics = await RunAnalyzer(AssignmentFlowProbeSource);

        await AssertCounts(diagnostics, ("EFFSYS003", 3), ("EFFSYS009", 13));
        var inclusionDiagnostics = diagnostics.Where(diagnostic => diagnostic.Id == "EFFSYS003").ToImmutableArray();
        await Assert.That(inclusionDiagnostics[0].Location.GetLineSpan().StartLinePosition.Line + 1).IsEqualTo(26);
        await Assert.That(inclusionDiagnostics[1].Location.GetLineSpan().StartLinePosition.Line + 1).IsEqualTo(36);
        await Assert.That(inclusionDiagnostics[2].Location.GetLineSpan().StartLinePosition.Line + 1).IsEqualTo(45);
    }
}
