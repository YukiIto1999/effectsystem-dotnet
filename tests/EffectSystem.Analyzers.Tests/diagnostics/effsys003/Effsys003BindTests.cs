using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>Bind 経路の要求型消去診断</summary>
public sealed class Effsys003BindTests
{
    /// <summary>Bind 系 callback 内の要求型消去に対する EFFSYS003 発火</summary>
    [Test]
    public async Task Effsys003_detects_effect_requirement_laundering_in_bind_and_select_many()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IRequireClock : IEffectRequirements;

            internal interface IRequireIdMint : IEffectRequirements;

            internal sealed class BothEnvironment : IRequireClock, IRequireIdMint;

            [EffectEnvironment]
            internal sealed partial record GeneratedEnvironment : IRequireClock, IRequireIdMint;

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
                internal static Effect<TRequirements, string, int> BindThroughObject<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Clock.Now<TRequirements>().Bind(_ =>
                        (Effect<TRequirements, string, int>)(object)IdMint.Next<BothEnvironment>());

                internal static Effect<TRequirements, string, int> BindThroughDynamic<TRequirements>()
                    where TRequirements : IRequireClock
                {
                    dynamic hidden = IdMint.Next<BothEnvironment>();
                    return Clock.Now<TRequirements>().Bind<int>(_ => hidden);
                }

                internal static Effect<TRequirements, string, int> SelectManyThroughObject<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Clock.Now<TRequirements>().SelectMany(
                        _ => (Effect<TRequirements, string, int>)(object)IdMint.Next<BothEnvironment>(),
                        (_, value) => value);

                internal static Effect<TRequirements, string, int> BindGeneratedEnvironment<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Clock.Now<TRequirements>().Bind(_ =>
                        (Effect<TRequirements, string, int>)(object)IdMint.Next<GeneratedEnvironment>());
            }
            """
        );

        await AssertCounts(diagnostics, ("EFFSYS003", 4), ("EFFSYS009", 8));
        await Assert
            .That(
                diagnostics.First(diagnostic => diagnostic.Id == "EFFSYS003").Descriptor.HelpLinkUri
            )
            .IsNotNull()
            .And.IsNotEmpty();
    }
}
