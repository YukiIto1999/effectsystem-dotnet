using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>Random の派生型が呼ぶ protected member の原始効果診断</summary>
public sealed class Effsys001RandomSampleTests
{
    /// <summary>Random の派生型から呼ぶ protected な Sample への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_random_sample_called_from_a_derived_type()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal sealed class Dice : System.Random
            {
                internal double Roll() => Sample();
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS001");
    }
}
