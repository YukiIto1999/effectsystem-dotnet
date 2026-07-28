using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys004;

/// <summary>閉包捕捉における interface contract の分類診断</summary>
public sealed class Effsys004InterfaceContractClassifierTests
{
    /// <summary>能力 contract の捕捉だけを報告する</summary>
    [Test]
    public async Task Effsys004_reports_only_captured_capability_contracts()
    {
        var diagnostics = await RunAnalyzer("""
            using EffectSystem.Domain;

            namespace Probe.Domain;

            internal interface IScorePolicy
            {
                int Score(int value);
            }

            internal interface IPort
            {
                int Read();
            }

            internal static class Capture
            {
                internal static Effect<NoRequirements, string, int> Values(
                    System.Collections.IComparer nonGenericComparer,
                    System.Collections.Generic.IComparer<int> genericComparer,
                    IScorePolicy policy,
                    System.Collections.Generic.IEnumerable<IPort[]> nestedCarrier,
                    IPort port) =>
                    new EffectContext<NoRequirements, string>().Sync(() =>
                        nonGenericComparer.Compare(0, 0) +
                        genericComparer.Compare(0, 0) +
                        policy.Score(0) +
                        nestedCarrier.GetHashCode() +
                        port.Read());
            }
            """);

        var diagnostics004 = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS004")
            .ToArray();
        var sources = new List<string>();
        foreach (var diagnostic in diagnostics004)
        {
            sources.Add(await DiagnosticSourceAsync(
                diagnostic,
                CancellationToken.None));
        }

        sources.Sort(StringComparer.Ordinal);
        await Assert.That(string.Join(",", sources)).IsEqualTo(
            "nestedCarrier,port");
    }
}
