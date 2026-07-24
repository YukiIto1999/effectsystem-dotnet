using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>Access 経路の要求制約診断</summary>
public sealed class Effsys003AccessTests
{
    private const string AccessRequirementEscalationProbeSource =
        """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IClock
            {
                Effect<NoRequirements, string, int> Now();
            }

            internal interface IIdMint
            {
                Effect<NoRequirements, string, int> Next();
                int Read();
            }

            internal interface IRequireClock : IEffectRequirements
            {
                IClock Clock { get; }
            }

            internal interface IRequireIdMint : IEffectRequirements
            {
                IIdMint IdMint { get; }
            }

            internal static class Composition
            {
                internal static Effect<TRequirements, string, int> ThroughExplicitCast<TRequirements>()
                    where TRequirements : IRequireClock =>
                    new EffectContext<TRequirements, string>().Access(requirements =>
                        ((IRequireIdMint)requirements).IdMint.Next());

                internal static Effect<TRequirements, string, int> ThroughAsCast<TRequirements>()
                    where TRequirements : class, IRequireClock =>
                    new EffectContext<TRequirements, string>().Access(requirements =>
                        (requirements as IRequireIdMint)!.IdMint.Next());

                internal static Effect<TRequirements, string, int> ThroughPattern<TRequirements>()
                    where TRequirements : IRequireClock =>
                    new EffectContext<TRequirements, string>().Access(requirements =>
                        requirements is IRequireIdMint hidden
                            ? hidden.IdMint.Next()
                            : new EffectContext<NoRequirements, string>().Sync(() => 0));

                internal static Effect<TRequirements, string, int> ThroughDynamic<TRequirements>()
                    where TRequirements : IRequireClock =>
                    new EffectContext<TRequirements, string>().Access(requirements =>
                        ((IRequireIdMint)(dynamic)requirements).IdMint.Next());

                internal static Effect<TRequirements, string, int> ThroughNestedSync<TRequirements>()
                    where TRequirements : IRequireClock =>
                    new EffectContext<TRequirements, string>().Access(requirements =>
                        new EffectContext<NoRequirements, string>().Sync(
                            () => ((IRequireIdMint)requirements).IdMint.Read()));

                internal static Effect<TRequirements, string, int> ThroughFullyDynamic<TRequirements>()
                    where TRequirements : IRequireClock =>
                    new EffectContext<TRequirements, string>().Access<int>(requirements =>
                    {
                        dynamic hidden = requirements;
                        return hidden.IdMint.Next();
                    });
            }
            """;

    /// <summary>Access callback 内の要求能力拡大に対する EFFSYS003 発火</summary>
    [Test]
    public async Task Effsys003_detects_access_requirement_constraint_escalation()
    {
        var diagnostics = await RunAnalyzer(AccessRequirementEscalationProbeSource);

        await AssertIds(
            diagnostics,
            "EFFSYS003", "EFFSYS003", "EFFSYS003",
            "EFFSYS003", "EFFSYS003", "EFFSYS003", "EFFSYS009");
    }

    /// <summary>Access 要求能力拡大ごとの単一診断</summary>
    [Test]
    public async Task Effsys003_reports_each_access_escalation_once()
    {
        var diagnostics = await RunAnalyzer("""
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IIdMint
            {
                Effect<NoRequirements, string, int> Next();
            }

            internal interface IRequireClock : IEffectRequirements;

            internal interface IRequireIdMint : IEffectRequirements
            {
                IIdMint IdMint { get; }
            }

            internal static class Composition
            {
                internal static Effect<TRequirements, string, int> Twice<TRequirements>()
                    where TRequirements : IRequireClock =>
                    new EffectContext<TRequirements, string>().Access(requirements =>
                    {
                        var hidden = (IRequireIdMint)requirements;
                        return hidden.IdMint.Next().Bind(_ => hidden.IdMint.Next());
                    });
            }
            """);

        await AssertIds(diagnostics, "EFFSYS003");
    }
}
