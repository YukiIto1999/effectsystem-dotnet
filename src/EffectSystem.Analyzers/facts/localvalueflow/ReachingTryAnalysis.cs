using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>例外領域からの正常終了と制御移譲を分けた到達解析</summary>
internal static class ReachingTryAnalysis
{
    /// <summary>catch の入力と全終了経路の finally の解析</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="operation">解析する try</param>
    /// <param name="incoming">try の直前の状態</param>
    /// <returns>finally を通過して次の文へ進む状態</returns>
    internal static FlowState Analyze(
        ReachingLocalValueAnalysis analysis,
        ITryOperation operation,
        FlowState incoming
    )
    {
        var scope = new ReachingTryScope(operation);
        analysis.Transfers.Scopes.Push(scope);
        var result = analysis.AnalyzeOperation(operation.Body, incoming);
        var bodyThrown = scope.Thrown;
        scope.Thrown = new FlowState([], false);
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
        var thrown = FlowStateMerger.Merge(bodyThrown, scope.Thrown);
        analysis.Transfers.Scopes.Pop();
        foreach (var departure in scope.Departures)
            analysis.Transfers.Depart(
                departure.Operation,
                Finalize(analysis, operation.Finally, departure.State)
            );
        analysis.Transfers.Throw(Finalize(analysis, operation.Finally, thrown));
        return Finalize(analysis, operation.Finally, result);
    }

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
}
