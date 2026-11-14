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

    /// <summary>代入先が non-null なら省略する合体代入の右辺だけにある初期化の拒否</summary>
    /// <returns>二つの未初期化 storage の診断の確認完了</returns>
    [Test]
    public async Task Effsys008_rejects_initialization_only_in_a_skipped_coalescing_assignment()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal sealed class Direct
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal Direct(object? gate, Effect<NoRequirements, string, int> effect)
                {
                    gate ??= (_field = effect);
                }
            }

            internal sealed class Argument
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal Argument(object? gate, Effect<NoRequirements, string, int> effect)
                {
                    gate ??= Store(_field = effect);
                }
                private static string Store(Effect<NoRequirements, string, int> effect) => "stored";
            }
            """
        );
        await AssertIds(diagnostics, "EFFSYS008", "EFFSYS008");
    }

    /// <summary>合体代入の前後の初期化と必ず評価する代入先の operand の初期化の許可</summary>
    /// <returns>診断の不在の確認完了</returns>
    [Test]
    public async Task Effsys008_accepts_initialization_independent_of_coalescing_assignment()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal sealed class Before
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal Before(object? gate, Effect<NoRequirements, string, int> effect)
                {
                    _field = effect;
                    gate ??= new object();
                }
            }

            internal sealed class After
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal After(object? gate, Effect<NoRequirements, string, int> effect)
                {
                    gate ??= new object();
                    _field = effect;
                }
            }

            internal sealed class Target
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal Target(object?[] gates, Effect<NoRequirements, string, int> effect)
                {
                    gates[Index(_field = effect)] ??= new object();
                }
                private static int Index(Effect<NoRequirements, string, int> effect) => 0;
            }
            """
        );
        await AssertIds(diagnostics);
    }
}
