using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>Effect 型消去との交差診断</summary>
public sealed class Effsys003ErasureInteractionTests
{
    /// <summary>未使用の Effect 型消去に対する EFFSYS009 単独発火</summary>
    [Test]
    public async Task Effsys003_ignores_unused_laundering_while_effsys009_prohibits_the_cast()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IRequireClock : IEffectRequirements;

            internal interface IRequireIdMint : IEffectRequirements;

            internal sealed class BothEnvironment : IRequireClock, IRequireIdMint;

            internal static class Clock
            {
                internal static Effect<TRequirements, string, int> Now<TRequirements>()
                    where TRequirements : IRequireClock => new Effect<TRequirements, string, int>(true);
            }

            internal static class IdMint
            {
                internal static Effect<TRequirements, string, int> Next<TRequirements>()
                    where TRequirements : IRequireIdMint => new Effect<TRequirements, string, int>(true);
            }

            internal static class Composition
            {
                internal static Effect<TRequirements, string, int> Compose<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Clock.Now<TRequirements>().Bind(_ =>
                    {
                        var ignored = (Effect<TRequirements, string, int>)(object)
                            IdMint.Next<BothEnvironment>();
                        return Clock.Now<TRequirements>();
                    });
            }
            """
        );

        await AssertCounts(diagnostics, ("EFFSYS009", 2));
    }

    /// <summary>dynamic 経由 Effect 復元に限定した EFFSYS009 発火</summary>
    [Test]
    public async Task Effsys003_allows_type_safe_paths_while_effsys009_rejects_dynamic_effect_recovery()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IClock
            {
                Effect<NoRequirements, string, int> Now();
            }

            internal interface IRequireClock : IEffectRequirements
            {
                IClock Clock { get; }
            }

            internal static class Clock
            {
                internal static Effect<TRequirements, string, int> Now<TRequirements>()
                    where TRequirements : IRequireClock => new Effect<TRequirements, string, int>(true);
            }

            internal static class Composition
            {
                internal static Effect<TRequirements, string, int> SameRequirements<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Clock.Now<TRequirements>().Bind(_ => Clock.Now<TRequirements>());

                internal static Effect<NoRequirements, string, int> LocallyProvided<TRequirements>(
                    TRequirements requirements)
                    where TRequirements : IRequireClock =>
                    Clock.Now<TRequirements>()
                        .Provide(requirements)
                        .Bind(_ => new EffectContext<NoRequirements, string>().Sync(() => 0));

                internal static Effect<TRequirements, string, int> DeclaredConstraint<TRequirements>()
                    where TRequirements : IRequireClock =>
                    new EffectContext<TRequirements, string>().Access(requirements => requirements.Clock.Now());

                internal static Effect<TRequirements, string, int> RedundantDeclaredCast<TRequirements>()
                    where TRequirements : IRequireClock =>
                    new EffectContext<TRequirements, string>().Access(requirements =>
                        ((IRequireClock)requirements).Clock.Now());

                internal static Effect<TRequirements, string, int> DeclaredDynamicMember<TRequirements>()
                    where TRequirements : IRequireClock =>
                    new EffectContext<TRequirements, string>().Access<int>(requirements =>
                    {
                        dynamic hidden = requirements;
                        return hidden.Clock.Now();
                    });

                internal static Effect<TRequirements, string, int> ObjectMember<TRequirements>()
                    where TRequirements : IRequireClock =>
                    new EffectContext<TRequirements, string>().Access(requirements =>
                        new EffectContext<NoRequirements, string>().Sync<int>(
                            () => ((dynamic)requirements).ToString().Length));
            }
            """
        );

        await AssertCounts(diagnostics, ("EFFSYS009", 1));
    }
}
