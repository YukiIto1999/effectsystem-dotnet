using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>再帰する値 delegate 面を持つ純粋方針の分類診断</summary>
public sealed class Effsys010RecursivePolicyTests
{
    /// <summary>循環する同期値 delegate 面の有限な判定</summary>
    [Test]
    public async Task Effsys010_allows_recursive_value_delegate_policy()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal delegate int RecursiveValue(RecursiveValue next);

            internal interface IRecursivePolicy
            {
                int Apply(RecursiveValue next, int value);
            }

            internal static class Use
            {
                internal static int Score(
                    IRecursivePolicy policy,
                    RecursiveValue next) =>
                    policy.Apply(next, 0);
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id is "EFFSYS010" or "AD0001"))
            .IsEqualTo(0);
    }
}
