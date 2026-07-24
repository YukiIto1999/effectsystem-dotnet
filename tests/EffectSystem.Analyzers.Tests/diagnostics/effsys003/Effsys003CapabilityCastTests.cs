using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>要求能力間 cast の診断</summary>
public sealed class Effsys003CapabilityCastTests
{
    /// <summary>未使用 Access 値の能力 cast ごとの EFFSYS003 発火</summary>
    [Test]
    public async Task Effsys003_reports_unused_access_narrowing_at_each_capability_cast()
    {
        var diagnostics = await RunAnalyzer("""
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IClock
            {
                Effect<NoRequirements, string, int> Now();
            }

            internal interface IIdMint
            {
                Effect<NoRequirements, string, int> Next();
            }

            internal interface IRequireClock : IEffectRequirements
            {
                IClock Clock { get; }
            }

            internal interface IRequireIdMint : IEffectRequirements
            {
                IIdMint IdMint { get; }
            }

            internal sealed class BothEnvironment : IRequireClock, IRequireIdMint
            {
                public IClock Clock => throw new System.NotImplementedException();
                public IIdMint IdMint => throw new System.NotImplementedException();
            }

            internal static class Composition
            {
                internal static Effect<TRequirements, string, Effect<TRequirements, string, int>> ProjectOnly<TRequirements>()
                    where TRequirements : IRequireClock
                {
                    var fx = new EffectContext<TRequirements, string>();
                    return fx.Access(requirements => requirements.Clock.Now())
                        .SelectMany(
                            _ => fx.Access(requirements => requirements.Clock.Now()),
                            (_, _) => (Effect<TRequirements, string, int>)(object)
                                new EffectContext<BothEnvironment, string>().Access(requirements => requirements.IdMint.Next()));
                }

                internal static Effect<TRequirements, string, int> UnusedNarrowing<TRequirements>()
                    where TRequirements : IRequireClock =>
                    new EffectContext<TRequirements, string>().Access(requirements =>
                    {
                        var ignored = (IRequireIdMint)requirements;
                        var checkedOnly = requirements is IRequireIdMint;
                        System.Func<Effect<NoRequirements, string, int>> unused =
                            () => ((IRequireIdMint)requirements).IdMint.Next();
                        return requirements.Clock.Now();
                    });
            }
            """);

        await AssertCounts(diagnostics, ("EFFSYS003", 3), ("EFFSYS009", 2));
    }

    private const string CapabilityCastAnchorProbeSource =
        """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IRequireClock : IEffectRequirements
            {
                object Hidden => new object();
            }

            internal interface IRequireIdMint : IEffectRequirements;

            internal interface IRequireBoth : IRequireClock, IRequireIdMint;

            internal class ClockEnvironment : IRequireClock;

            internal sealed class SealedClockEnvironment : IRequireClock;

            internal static class CapabilityCasts
            {
                internal static void FromGeneric<TRequirements>(TRequirements requirements)
                    where TRequirements : class, IEffectRequirements
                {
                    _ = (IRequireIdMint)requirements;
                    _ = requirements as IRequireIdMint;
                    _ = requirements is IRequireIdMint;
                    _ = requirements is IRequireIdMint minted;
                    _ = requirements is not IRequireIdMint;
                    _ = (IRequireIdMint)(object)requirements;
                }

                internal static void FromNestedPattern(IRequireClock requirements) =>
                    _ = requirements is { Hidden: IRequireIdMint };

                internal static void FromNoRequirements(NoRequirements requirements)
                {
                    _ = (IRequireIdMint)(object)requirements;
                    _ = (object)requirements as IRequireIdMint;
                    _ = (object)requirements is IRequireIdMint;
                }

                internal static void ThroughSafeOuterCast<TRequirements>(TRequirements requirements)
                    where TRequirements : IRequireClock =>
                    _ = (IRequireIdMint)(IRequireBoth)requirements;

                internal static void FromInterface(IRequireClock requirements) =>
                    _ = (IRequireIdMint)requirements;

                internal static void FromConcreteEnvironment(ClockEnvironment requirements) =>
                    _ = (IRequireIdMint)requirements;

                internal static void FromRuntimeErasedSealedEnvironment(SealedClockEnvironment requirements) =>
                    _ = (IRequireIdMint)(object)requirements;

                internal static void AlreadyDeclared<TRequirements>(TRequirements requirements)
                    where TRequirements : IRequireClock
                {
                    _ = (IRequireClock)requirements;
                    _ = requirements is IRequireClock;
                }
            }
            """;

    /// <summary>effect callback 外の能力 cast 式を指す診断位置</summary>
    [Test]
    public async Task Effsys003_anchors_capability_casts_outside_effect_callbacks()
    {
        var diagnostics = await RunAnalyzer(CapabilityCastAnchorProbeSource);

        await Assert.That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS003")).IsEqualTo(14);
    }
}
