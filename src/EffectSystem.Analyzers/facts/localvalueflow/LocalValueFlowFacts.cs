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
        int beforePosition) =>
        new LocalValueFlow.ReachingLocalValueAnalysis(
            local,
            beforePosition).Analyze(controlFlowGraph);
}
