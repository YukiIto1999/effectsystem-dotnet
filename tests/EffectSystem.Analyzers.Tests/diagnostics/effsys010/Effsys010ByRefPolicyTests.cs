using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>参照を公開する方針 contract の分類診断</summary>
public sealed class Effsys010ByRefPolicyTests
{
    private const string ProbeSource =
        """
        namespace Probe.Domain;

        internal interface IRefParameterPolicy
        {
            int Transform(ref int value);
        }

        internal interface IOutParameterPolicy
        {
            int Transform(out int value);
        }

        internal interface IInParameterPolicy
        {
            int Transform(in int value);
        }

        internal interface IRefReturnPolicy
        {
            ref int Transform(int value);
        }

        internal interface IRefReadonlyReturnPolicy
        {
            ref readonly int Transform(int value);
        }

        internal interface IRefPropertyPolicy
        {
            ref int Current { get; }
            int Transform(int value);
        }

        internal interface IRefReadonlyPropertyPolicy
        {
            ref readonly int Current { get; }
            int Transform(int value);
        }

        internal interface IByValuePolicy
        {
            int Current { get; }
            int Transform(int value);
        }

        internal static class Use
        {
            internal static void Capture(
                IRefParameterPolicy refParameter,
                IOutParameterPolicy outParameter,
                IInParameterPolicy inParameter,
                IRefReturnPolicy refReturn,
                IRefReadonlyReturnPolicy refReadonlyReturn,
                IRefPropertyPolicy refProperty,
                IRefReadonlyPropertyPolicy refReadonlyProperty,
                IByValuePolicy byValue)
            {
            }
        }
        """;

    /// <summary>by-ref surface を拒否し、by-value surface を維持する</summary>
    [Test]
    public async Task Effsys010_rejects_by_ref_policy_surfaces()
    {
        var diagnostics = await RunAnalyzer(ProbeSource);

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
            "inParameter,outParameter,refParameter,refProperty," +
            "refReadonlyProperty,refReadonlyReturn,refReturn");
    }
}
