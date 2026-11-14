using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>一つの本体の中の変数が位置の直前で null か null でないかを解析の循環を打ち切って求める問合せ</summary>
/// <param name="root">変数を含む本体の起点</param>
/// <param name="entries">引数の呼出し時の値の開始状態を呼出し側の文脈から決める問合せで、呼出し側を持たない単独の本体なら null</param>
/// <remarks>
/// 同じ変数と位置の問合せの答えを一度だけ求めて保つ規則
/// 求めている最中の変数と位置への再入は解析の循環として決められない状態を返す規則
/// 決められない状態は右辺を評価し得る経路を残すので、循環を打ち切った答えを保っても確実さを増やさない規則
/// 引数の開始状態は問合せの起点の変数も解析が辿る他の変数も同じ問合せから決める規則
/// 本体と入れ子の関数のどこでも書き換えられない引数は、読む位置に依らず呼出し時の値の開始状態だけで決める規則
/// </remarks>
internal sealed class ReachingNullOracle(IOperation root, IParameterEntries? entries = null)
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

        if (IsActive(variable, position))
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

    /// <summary>変数と位置の答えを求めている最中かの判定</summary>
    /// <param name="variable">調べるローカル変数か引数</param>
    /// <param name="position">値を観測する構文位置</param>
    /// <returns>同じ変数と位置の答えを求めている最中なら true</returns>
    private bool IsActive(ISymbol variable, int position)
    {
        foreach (var query in _active)
        {
            if (
                query.Position == position
                && SymbolEqualityComparer.Default.Equals(query.Variable, variable)
            )
                return true;
        }

        return false;
    }

    /// <summary>変数と位置の答えの計算</summary>
    /// <param name="variable">調べるローカル変数か引数</param>
    /// <param name="position">値を観測する構文位置</param>
    /// <returns>書き換えられない引数なら開始状態から、他は本体の解析の結果から証明した null の有無</returns>
    /// <remarks>書き換えられない引数は、読む位置が捕捉する関数の中でも呼出し時の値を持つので、位置の解析を経ずに開始状態だけで決める規則</remarks>
    private NullState Compute(ISymbol variable, int position)
    {
        if (
            variable is IParameterSymbol parameter
            && VariableWriteIndex.IsUnwritten(root, parameter)
        )
        {
            return ValueNullness.Of(
                [],
                entries?.EntryOf(parameter) ?? IncomingState.Unfiltered,
                null
            );
        }

        _active.Add((variable, position));
        try
        {
            var analysis = new ReachingLocalValueAnalysis(variable, position, this, entries);
            var reaching = analysis.AnalyzeRoot(root, analysis.StartState());
            return analysis.IsTracked()
                ? ValueNullness.Of(reaching.Values, reaching.Incoming, this)
                : NullState.Unknown;
        }
        finally
        {
            _active.RemoveAt(_active.Count - 1);
        }
    }
}
