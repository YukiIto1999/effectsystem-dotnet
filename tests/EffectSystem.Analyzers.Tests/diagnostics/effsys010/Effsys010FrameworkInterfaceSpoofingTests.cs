using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>framework 完全修飾名を偽装した source interface の分類診断</summary>
public sealed class Effsys010FrameworkInterfaceSpoofingTests
{
    /// <summary>source 所有の IComparer を正規の純粋方針として扱わないこと</summary>
    [Test]
    public async Task Effsys010_rejects_source_owned_framework_comparer()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace System.Collections.Generic
            {
                public interface IComparer<T>
                {
                    int Compare(T left, T right);
                }
            }

            namespace Probe.Domain
            {
                internal static class Use
                {
                    internal static void Capture(
                        global::System.Collections.Generic.IComparer<int> sourceComparer)
                    {
                    }
                }
            }
            """
        );

        await AssertSingleDiagnosticSource(diagnostics, "sourceComparer");
    }

    /// <summary>source 所有の IOrderedEnumerable を正規 carrier として扱わないこと</summary>
    [Test]
    public async Task Effsys010_rejects_source_owned_ordered_enumerable()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace System.Linq
            {
                public interface IOrderedEnumerable<T>
                {
                    int Count(T value);
                }
            }

            namespace Probe.Domain
            {
                internal static class Use
                {
                    internal static void Capture(
                        global::System.Linq.IOrderedEnumerable<int> sourceOrdered)
                    {
                    }
                }
            }
            """
        );

        await AssertSingleDiagnosticSource(diagnostics, "sourceOrdered");
    }

    /// <summary>EFFSYS010 が指定した source だけを報告したかの確認</summary>
    private static async Task AssertSingleDiagnosticSource(
        IEnumerable<Microsoft.CodeAnalysis.Diagnostic> diagnostics,
        string expectedSource
    )
    {
        var diagnostics010 = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS010")
            .ToArray();
        await Assert.That(diagnostics010.Length).IsEqualTo(1);
        await Assert
            .That(await DiagnosticSourceAsync(diagnostics010[0], CancellationToken.None))
            .IsEqualTo(expectedSource);
    }
}
