using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>能力復元における interface contract の分類診断</summary>
public sealed class Effsys003InterfaceContractClassifierTests
{
    /// <summary>object からの能力復元だけの報告</summary>
    [Test]
    public async Task Effsys003_reports_only_capability_contract_recovery()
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

            internal static class Recover
            {
                internal static void FromObject(object source)
                {
                    _ = (System.Collections.IComparer)source;
                    _ = (System.Collections.Generic.IComparer<int>)source;
                    _ = (IScorePolicy)source;
                    _ = (IPort)source;
                    _ = (System.Collections.Generic.IEnumerable<IPort[]>)source;
                }
            }
            """
        );

        var diagnostics003 = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS003")
            .ToArray();
        var sources = new List<string>();
        foreach (var diagnostic in diagnostics003)
        {
            sources.Add(await DiagnosticSourceAsync(diagnostic, CancellationToken.None));
        }

        sources.Sort(StringComparer.Ordinal);
        await Assert
            .That(string.Join(",", sources))
            .IsEqualTo(
                "(IPort)source," + "(System.Collections.Generic.IEnumerable<IPort[]>)source"
            );
    }
}
