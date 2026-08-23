using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>data carrier に入れ子になった能力 material の分類診断</summary>
public sealed class Effsys010NestedCarrierMaterialTests
{
    /// <summary>型構造を再帰し、opaque な class の内部は検査しないこと</summary>
    [Test]
    public async Task Effsys010_finds_capabilities_nested_in_carrier_types()
    {
        var diagnostics = await RunAnalyzer("""
            using System.Collections.Generic;
            using System.Linq;

            namespace Probe.Domain;

            internal interface IPort
            {
                int Read();
            }

            internal sealed class OpaqueHolder
            {
                private IPort Port => default!;
            }

            internal sealed class Outer<T>
            {
                internal sealed class Token;
            }

            internal static class Use
            {
                internal static void Capture(
                    IOrderedEnumerable<IPort[]> arrayCarrier,
                    IOrderedEnumerable<List<IPort>> genericCarrier,
                    IOrderedEnumerable<Outer<IPort>.Token> containingCarrier,
                    IOrderedEnumerable<OpaqueHolder> opaqueCarrier)
                {
                }

                internal static void CaptureConstraint<T, TRecursive>(
                    IOrderedEnumerable<T> constraintCarrier,
                    IOrderedEnumerable<TRecursive> recursiveCarrier)
                    where T : IEnumerable<IPort[]>
                    where TRecursive : IEnumerable<TRecursive>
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
            "arrayCarrier,constraintCarrier,containingCarrier,genericCarrier");
        await Assert.That(diagnostics.Count(
            diagnostic => diagnostic.Id == "AD0001")).IsEqualTo(0);
    }
}
