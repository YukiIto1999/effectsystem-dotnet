using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>ローカル値の到達経路解析</summary>
internal static class LocalValueFlowFacts
{
    /// <summary>指定位置へ流入し得るローカル変数値の収集</summary>
    /// <param name="local">追跡対象のローカル変数</param>
    /// <param name="controlFlowGraph">値の経路を調べる制御フロー</param>
    /// <param name="beforePosition">解析を打ち切る構文位置</param>
    /// <returns>指定位置へ到達可能な値の一覧</returns>
    internal static List<IOperation> ReachingLocalValues(
        ILocalSymbol local,
        ControlFlowGraph controlFlowGraph,
        int beforePosition
    ) =>
        new LocalValueFlow.ReachingLocalValueAnalysis(local, beforePosition).Analyze(
            controlFlowGraph
        );

    /// <summary>制御フローを持たない本体 operation の指定位置へ流入し得るローカル変数値の収集</summary>
    /// <param name="local">追跡対象のローカル変数</param>
    /// <param name="root">値の経路を調べる本体の起点 operation</param>
    /// <param name="beforePosition">解析を打ち切る構文位置</param>
    /// <returns>指定位置へ到達可能な値の一覧</returns>
    internal static List<IOperation> ReachingLocalValues(
        ILocalSymbol local,
        IOperation root,
        int beforePosition
    ) =>
        new LocalValueFlow.ReachingLocalValueAnalysis(local, beforePosition)
            .AnalyzeOperation(root, new LocalValueFlow.FlowState([], canContinue: true))
            .Values;

    /// <summary>制御フローを持たない本体 operation の指定位置へ到達するローカル変数か引数の値の収集</summary>
    /// <param name="symbol">追跡対象のローカル変数か引数</param>
    /// <param name="root">値の経路を調べる本体の起点 operation</param>
    /// <param name="beforePosition">解析を打ち切る構文位置</param>
    /// <returns>到達する定義値と引数の呼出し時の値の残存</returns>
    internal static ReachingValues ReachingSymbolValues(
        ISymbol symbol,
        IOperation root,
        int beforePosition
    )
    {
        var analysis = new LocalValueFlow.ReachingLocalValueAnalysis(symbol, beforePosition);
        var state = analysis.AnalyzeOperation(root, analysis.StartState());
        return new ReachingValues(state.Values, state.IncomingReaches);
    }

    /// <summary>本体の開始時の値が指定位置へ到達するかの判定</summary>
    /// <param name="symbol">追跡対象の変数か自身の storage</param>
    /// <param name="root">値の経路を調べる本体</param>
    /// <param name="beforePosition">代入前の状態を調べる構文位置</param>
    /// <param name="incomingInitially">本体の開始時に初期値が残る場合の true</param>
    /// <returns>指定位置へ書換え前の初期値が到達する場合に true</returns>
    internal static bool InitialValueReaches(
        ISymbol symbol,
        IOperation root,
        int beforePosition,
        bool incomingInitially
    )
    {
        var analysis = new ReachingLocalValueAnalysis(symbol, beforePosition);
        var state = analysis.AnalyzeOperation(
            root,
            new FlowState([], canContinue: true, incomingReaches: incomingInitially)
        );
        return state.CanContinue && state.IncomingReaches;
    }
}
