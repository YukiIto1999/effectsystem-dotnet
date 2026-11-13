using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys008;

/// <summary>constructor の正常終了までの評価順序と省略する式の検査</summary>
public sealed class Effsys008ConstructorEvaluationOrderTests
{
    /// <summary>return の後に必ず実行する finally の初期化の許可</summary>
    /// <returns>診断の不在の確認完了</returns>
    [Test]
    public async Task Effsys008_accepts_initialization_in_finally_before_return_completes()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;
            namespace Probe.Infrastructure;
            internal sealed class Storage
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal Storage(Effect<NoRequirements, string, int> effect)
                {
                    try { return; }
                    finally { _field = effect; }
                }
            }
            """
        );
        await AssertIds(diagnostics);
    }

    /// <summary>短絡評価で代入を省略する正常経路の拒否</summary>
    /// <returns>未初期化 storage の診断の確認完了</returns>
    [Test]
    public async Task Effsys008_rejects_initialization_only_in_a_short_circuited_operand()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;
            namespace Probe.Infrastructure;
            internal sealed class Storage
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal Storage(bool assign, Effect<NoRequirements, string, int> effect)
                {
                    _ = assign && Store(_field = effect);
                }
                private static bool Store(Effect<NoRequirements, string, int> effect) => true;
            }
            """
        );
        await AssertIds(diagnostics, "EFFSYS008");
    }
}
