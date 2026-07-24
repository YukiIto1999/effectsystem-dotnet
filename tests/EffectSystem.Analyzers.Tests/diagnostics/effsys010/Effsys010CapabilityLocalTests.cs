using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>能力型 local 宣言の保持診断</summary>
public sealed class Effsys010CapabilityLocalTests
{
    /// <summary>runtime 型から復元した能力 local に対する EFFSYS010 発火</summary>
    [Test]
    public async Task Effsys010_prohibits_capability_locals_recovered_from_runtime_types()
    {
        var diagnostics = await RunAnalyzer("""
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IPort
            {
                Effect<NoRequirements, string, int> Read();
            }

            internal interface IRequireClock : IEffectRequirements;

            internal interface IRequirePort : IEffectRequirements
            {
                IPort Port { get; }
            }

            internal static class Laundering
            {
                internal static Effect<TRequirements, string, int> RecoverCast<TRequirements>()
                    where TRequirements : IRequireClock =>
                    new EffectContext<TRequirements, string>().Access(requirements =>
                    {
                        object hidden = requirements;
                        IRequirePort recoveredCast = (IRequirePort)hidden;
                        return recoveredCast.Port.Read();
                    });

                internal static Effect<TRequirements, string, int> RecoverPattern<TRequirements>()
                    where TRequirements : IRequireClock =>
                    new EffectContext<TRequirements, string>().Access(requirements =>
                    {
                        object hidden = requirements;
                        return hidden is IRequirePort recoveredPattern
                            ? recoveredPattern.Port.Read()
                            : new EffectContext<NoRequirements, string>().Sync(() => 0);
                    });
            }
            """);

        var declarations = diagnostics.Where(diagnostic => diagnostic.Id == "EFFSYS010").ToImmutableArray();
        await Assert.That(declarations.Length).IsEqualTo(2);
        var names = declarations
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText()
                .ToString(diagnostic.Location.SourceSpan))
            .Order()
            .ToArray();
        await Assert.That(names).IsEquivalentTo(["recoveredCast", "recoveredPattern"]);
        await Assert.That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS003")).IsEqualTo(2);
    }

    private const string CapabilityLocalFlowProbeSource =
        """
            namespace Probe.Application
            {
                internal interface IPort;

                internal static class Laundering
                {
                internal static void Recover(
                    object[] values,
                    object value,
                    Probe.Infrastructure.Wrapper wrapper)
                {
                    foreach (IPort fromLoop in values)
                    {
                    }

                    Probe.Infrastructure.External.TryGet(out IPort fromOut);
                    (IPort fromTuple, _) = ((IPort)value, 0);
                    _ = value is IPort { } fromRecursive;
                    switch (wrapper)
                    {
                        case { Port: var fromVar }:
                            break;
                    }
                }
            }

            internal interface IExecutablePort
            {
                static void Recover(object value)
                {
                    IPort interfaceLocal = (IPort)value;
                    static IPort Forward(IPort localFunctionPort) => localFunctionPort;
                    System.Func<IPort, IPort> identity = lambdaPort => lambdaPort;
                    _ = interfaceLocal;
                    _ = identity;
                }
            }
            }

            namespace Probe.Infrastructure
            {
                internal sealed record Wrapper(Probe.Application.IPort Port);

                internal static class External
                {
                    internal static bool TryGet(out Probe.Application.IPort port)
                    {
                        port = null!;
                        return false;
                    }
                }
            }
            """;

    /// <summary>宣言構文を問わない能力型 local に対する EFFSYS010 発火</summary>
    [Test]
    public async Task Effsys010_prohibits_foreach_out_and_deconstruction_capability_locals()
    {
        var diagnostics = await RunAnalyzer(CapabilityLocalFlowProbeSource);

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS010")
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText()
                .ToString(diagnostic.Location.SourceSpan))
            .Order()
            .ToArray();
        await Assert.That(string.Join(",", names))
            .IsEqualTo(
                "fromLoop,fromOut,fromRecursive,fromTuple,fromVar,interfaceLocal,lambdaPort,localFunctionPort");
    }
}
