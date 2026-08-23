using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>同じ generic base を異なる構築型で継承する方針の分類診断</summary>
public sealed class Effsys010ConstructedInheritanceOrderTests
{
    /// <summary>安全型と能力型の継承順にかかわらず能力を報告すること</summary>
    [Test]
    public async Task Effsys010_checks_each_constructed_base_independently()
    {
        var diagnostics = await RunAnalyzer("""
            namespace Probe.Domain;

            internal interface IPort
            {
                int Read();
            }

            internal interface IBasePolicy<T>
            {
                T Transform(T value);
            }

            internal interface ISafeThenCapability :
                IBasePolicy<int>,
                IBasePolicy<IPort>;

            internal interface ICapabilityThenSafe :
                IBasePolicy<IPort>,
                IBasePolicy<int>;

            internal static class Use
            {
                internal static void Capture(
                    ISafeThenCapability safeThenCapability,
                    ICapabilityThenSafe capabilityThenSafe)
                {
                }
            }
            """);

        var sources = new List<string>();
        foreach (var diagnostic in diagnostics.Where(
            candidate => candidate.Id == "EFFSYS010"))
        {
            sources.Add(await DiagnosticSourceAsync(
                diagnostic,
                CancellationToken.None));
        }

        sources.Sort(StringComparer.Ordinal);
        await Assert.That(string.Join(",", sources)).IsEqualTo(
            "capabilityThenSafe,safeThenCapability");
    }
}
