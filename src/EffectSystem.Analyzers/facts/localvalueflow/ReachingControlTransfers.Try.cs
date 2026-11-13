using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>try の例外経路と finally を通る制御移譲を持つ到達状態の合流</summary>
internal sealed partial class ReachingControlTransfers
{
    /// <summary>解析中の最も内側の try 領域</summary>
    private TryRegion? _region;

    /// <summary>catch の入力と全終了経路の finally の解析</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="operation">解析する try</param>
    /// <param name="incoming">try の直前の状態</param>
    /// <returns>finally を通過して次の文へ進む状態</returns>
    internal FlowState AnalyzeTry(
        ReachingLocalValueAnalysis analysis,
        ITryOperation operation,
        FlowState incoming
    )
    {
        var enclosing = _region;
        _region = new TryRegion(operation);
        var result = analysis.AnalyzeOperation(operation.Body, incoming);
        var bodyThrown = _region.Thrown;
        _region.Thrown = new FlowState([], false);
        var catchInput = FlowStateMerger.Merge(incoming, bodyThrown);
        foreach (var handler in operation.Catches)
        {
            var filtered = handler.Filter is { } filter
                ? analysis.AnalyzeOperation(filter, catchInput)
                : catchInput;
            result = FlowStateMerger.Merge(
                result,
                analysis.AnalyzeOperation(handler.Handler, filtered)
            );
        }
        var closed = _region;
        _region = enclosing;
        var thrown = FlowStateMerger.Merge(bodyThrown, closed.Thrown);
        foreach (var departure in closed.Departures)
            Depart(departure.Operation, Finalize(analysis, operation.Finally, departure.State));
        Throw(Finalize(analysis, operation.Finally, thrown));
        return Finalize(analysis, operation.Finally, result);
    }

    /// <summary>分岐が現在の try 領域を出るかの判定</summary>
    /// <param name="region">現在の try 領域</param>
    /// <param name="operation">分岐か return</param>
    /// <returns>return か領域の外への分岐なら true</returns>
    private bool Exits(TryRegion region, IOperation operation) =>
        operation is not IBranchOperation branch
        || _owners is null
        || !_owners.TryGetValue(branch.Target, out var owner)
        || !region.Operation.Syntax.Span.Contains(owner.Syntax.Span);

    /// <summary>到達した経路に対する finally の実行</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="block">finally の本体か不在を示す null</param>
    /// <param name="state">finally へ入る経路の状態</param>
    /// <returns>finally の評価後の状態</returns>
    private static FlowState Finalize(
        ReachingLocalValueAnalysis analysis,
        IBlockOperation? block,
        FlowState state
    ) => block is not null && state.CanContinue ? analysis.AnalyzeOperation(block, state) : state;

    /// <summary>この所有者だけが更新する try 領域の作業状態</summary>
    /// <param name="operation">この領域を所有する try</param>
    private sealed class TryRegion(ITryOperation operation)
    {
        /// <summary>この領域を所有する try</summary>
        /// <value>source の try operation</value>
        internal ITryOperation Operation { get; } = operation;

        /// <summary>finally の評価後に再開する分岐と return</summary>
        /// <value>所有者の外へ渡さない移譲の記録</value>
        internal List<Departure> Departures { get; } = [];

        /// <summary>現在の本体か handler から例外へ移る状態</summary>
        /// <value>所有者が合流と本体から handler への切替えを行う例外の状態</value>
        internal FlowState Thrown { get; set; } = new([], false);
    }

    /// <summary>try 領域を出る分岐か return の記録</summary>
    /// <param name="Operation">移譲する分岐か return</param>
    /// <param name="State">移譲する直前の状態</param>
    private readonly record struct Departure(IOperation Operation, FlowState State);
}
