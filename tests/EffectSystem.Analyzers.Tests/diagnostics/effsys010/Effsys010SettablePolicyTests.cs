using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>書き換え可能 property を持つ方針 contract の分類診断</summary>
public sealed class Effsys010SettablePolicyTests
{
    /// <summary>直接または継承した setter を能力として報告する</summary>
    [Test]
    public async Task Effsys010_rejects_direct_and_inherited_setters()
    {
        var diagnostics = await RunAnalyzer("""
            namespace Probe.Domain;

            internal interface IDirectSetterPolicy
            {
                int Current { get; set; }
                int Score(int value);
            }

            internal interface IBaseSetterPolicy
            {
                int Current { get; set; }
                int Score(int value);
            }

            internal interface IInheritedSetterPolicy : IBaseSetterPolicy;

            internal interface IGetterOnlyPolicy
            {
                int Current { get; }
                int Score(int value);
            }

            internal static class Use
            {
                internal static void Capture(
                    IDirectSetterPolicy directSetter,
                    IInheritedSetterPolicy inheritedSetter,
                    IGetterOnlyPolicy getterOnly)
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
            "directSetter,inheritedSetter");
    }
}
