using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>一つの本体の中の変数が位置の直前で null か null でないかを解析の循環を打ち切って求める問合せ</summary>
/// <param name="root">変数を含む本体の起点</param>
/// <remarks>
/// 同じ変数と位置の問合せの答えを一度だけ求めて保つ規則
/// 求めている最中の変数と位置への再入は解析の循環として決められない状態を返す規則
/// 決められない状態は右辺を評価し得る経路を残すので、循環を打ち切った答えを保っても確実さを増やさない規則
/// </remarks>
internal sealed class ReachingNullOracle(IOperation root)
{
    /// <summary>変数と位置ごとに求めた答え</summary>
    private readonly Dictionary<ISymbol, Dictionary<int, NullState>> _answers = new(
        SymbolEqualityComparer.Default
    );

    /// <summary>答えを求めている最中の変数と位置</summary>
    private readonly List<(ISymbol Variable, int Position)> _active = [];

    /// <summary>変数が位置の直前で null か null でないかの判定</summary>
    /// <param name="variable">調べるローカル変数か引数</param>
    /// <param name="position">値を観測する構文位置</param>
    /// <returns>全ての書込みを位置で追えて、到達する定義値と開始時の値から証明できる場合だけその状態で、他と解析の循環は決められない状態</returns>
    internal NullState StateAt(ISymbol variable, int position)
    {
        if (variable is not (ILocalSymbol or IParameterSymbol))
            return NullState.Unknown;

        if (
            _answers.TryGetValue(variable, out var previous)
            && previous.TryGetValue(position, out var known)
        )
            return known;

        if (
            _active.Exists(query =>
                query.Position == position
                && SymbolEqualityComparer.Default.Equals(query.Variable, variable)
            )
        )
            return NullState.Unknown;

        var state = Compute(variable, position);
        if (!_answers.TryGetValue(variable, out var answers))
        {
            answers = [];
            _answers[variable] = answers;
        }

        answers[position] = state;
        return state;
    }

    /// <summary>変数と位置の答えの計算</summary>
    /// <param name="variable">調べるローカル変数か引数</param>
    /// <param name="position">値を観測する構文位置</param>
    /// <returns>本体の解析の結果から証明した null の有無</returns>
    private NullState Compute(ISymbol variable, int position)
    {
        _active.Add((variable, position));
        try
        {
            var analysis = new ReachingLocalValueAnalysis(variable, position, this);
            var reaching = analysis.AnalyzeRoot(root, analysis.StartState());
            return analysis.IsTracked()
                ? ValueNullness.Of(reaching.Values, reaching.Incoming)
                : NullState.Unknown;
        }
        finally
        {
            _active.RemoveAt(_active.Count - 1);
        }
    }
}
