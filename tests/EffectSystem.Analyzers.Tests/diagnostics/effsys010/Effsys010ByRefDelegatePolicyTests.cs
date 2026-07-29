using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>参照を公開する delegate 方針 contract の分類診断</summary>
public sealed class Effsys010ByRefDelegatePolicyTests
{
    private const string ProbeSource =
        """
        namespace Probe.Domain;

        internal delegate ref int RefReturnDelegate(int value);
        internal delegate ref readonly int RefReadonlyReturnDelegate(int value);
        internal delegate int RefParameterDelegate(ref int value);
        internal delegate int InParameterDelegate(in int value);
        internal delegate int OutParameterDelegate(out int value);
        internal delegate int ByValueDelegate(int value);

        internal interface IRefReturnDelegatePolicy
        {
            int Transform(RefReturnDelegate callback, int value);
        }

        internal interface IRefReadonlyReturnDelegatePolicy
        {
            int Transform(RefReadonlyReturnDelegate callback, int value);
        }

        internal interface IRefParameterDelegatePolicy
        {
            int Transform(RefParameterDelegate callback, int value);
        }

        internal interface IInParameterDelegatePolicy
        {
            int Transform(InParameterDelegate callback, int value);
        }

        internal interface IOutParameterDelegatePolicy
        {
            int Transform(OutParameterDelegate callback, int value);
        }

        internal interface IByValueDelegatePolicy
        {
            int Transform(ByValueDelegate callback, int value);
        }

        internal static class Use
        {
            internal static void Capture(
                IRefReturnDelegatePolicy refReturnDelegate,
                IRefReadonlyReturnDelegatePolicy refReadonlyReturnDelegate,
                IRefParameterDelegatePolicy refDelegate,
                IInParameterDelegatePolicy inDelegate,
                IOutParameterDelegatePolicy outDelegate,
                IByValueDelegatePolicy byValueDelegate)
            {
            }
        }
        """;

    /// <summary>delegate の参照 surface を拒否し、値 surface を維持する</summary>
    [Test]
    public async Task Effsys010_rejects_by_ref_delegate_surfaces()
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
            "inDelegate,outDelegate,refDelegate," +
            "refReadonlyReturnDelegate,refReturnDelegate");
    }
}
