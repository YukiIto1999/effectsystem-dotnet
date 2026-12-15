using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys012;

/// <summary>durable storage における interface contract の分類診断</summary>
public sealed class Effsys012InterfaceContractClassifierTests
{
    /// <summary>純粋方針を可変 durable storage の検査対象へ残すこと</summary>
    [Test]
    public async Task Effsys012_checks_mutable_pure_policy_storage()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal interface IScorePolicy
            {
                int Score(int value);
            }

            internal interface IPort
            {
                int Read();
            }

            internal sealed class PolicyHolder(IScorePolicy policy)
            {
                internal void Replace(IScorePolicy next) => policy = next;
            }

            internal sealed class PortHolder(IPort port)
            {
                internal void Replace(IPort next) => port = next;
            }

            internal sealed class NestedCarrierHolder(
                System.Collections.Generic.IEnumerable<IPort[]> nestedCarrier)
            {
                internal void Replace(
                    System.Collections.Generic.IEnumerable<IPort[]> next) =>
                    nestedCarrier = next;
            }
            """
        );

        var diagnostics012 = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS012")
            .ToArray();
        await Assert.That(diagnostics012.Length).IsEqualTo(1);
        await Assert
            .That(await DiagnosticSourceAsync(diagnostics012[0], CancellationToken.None))
            .IsEqualTo("policy");
    }
}
