using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>代替経路と暗黙の解放を逐次実行と混同しない source の分岐解析</summary>
internal static class ReachingLocalBranchAnalysis
{
    /// <summary>分岐か反復か using の到達状態の解析</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="operation">解析する operation</param>
    /// <param name="incoming">評価前の状態</param>
    /// <param name="result">代替経路の合流か解放を通過した状態</param>
    /// <returns>分岐か反復か using を解析した場合に true</returns>
    internal static bool TryAnalyze(
        ReachingLocalValueAnalysis analysis,
        IOperation operation,
        FlowState incoming,
        out FlowState result
    )
    {
        switch (operation)
        {
            case IConditionalOperation conditional:
                result = AnalyzeConditional(analysis, conditional, incoming);
                return true;
            case ISwitchOperation selection:
                result = AnalyzeSwitch(analysis, selection, incoming);
                return true;
            case ILoopOperation loop:
                result = ReachingLoopAnalysis.Analyze(analysis, loop, incoming);
                return true;
            case IUsingOperation scoped:
                result = AnalyzeUsing(analysis, scoped, incoming);
                return true;
            default:
                return ReachingExpressionBranches.TryAnalyze(
                    analysis,
                    operation,
                    incoming,
                    out result
                );
        }
    }

    /// <summary>条件の評価と成立し得る各経路の解析</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="operation">条件付きの分岐</param>
    /// <param name="incoming">条件の評価前の状態</param>
    /// <returns>成立し得る経路の合流</returns>
    private static FlowState AnalyzeConditional(
        ReachingLocalValueAnalysis analysis,
        IConditionalOperation operation,
        FlowState incoming
    )
    {
        var tested = analysis.AnalyzeOperation(operation.Condition, incoming);
        var whenTrue = ReachingLoopAnalysis.CanChoose(operation.Condition, true)
            ? analysis.AnalyzeOperation(operation.WhenTrue, tested)
            : new FlowState([], false);
        var whenFalse = new FlowState([], false);
        if (ReachingLoopAnalysis.CanChoose(operation.Condition, false))
            whenFalse = operation.WhenFalse is { } alternative
                ? analysis.AnalyzeOperation(alternative, tested)
                : tested;
        return FlowStateMerger.Merge(whenTrue, whenFalse);
    }

    /// <summary>switch の case と goto case と break の解析</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="operation">解析する switch</param>
    /// <param name="incoming">入力の評価前の状態</param>
    /// <returns>case か非一致の経路と break の合流</returns>
    private static FlowState AnalyzeSwitch(
        ReachingLocalValueAnalysis analysis,
        ISwitchOperation operation,
        FlowState incoming
    )
    {
        var input = analysis.AnalyzeOperation(operation.Value, incoming);
        var result = new FlowState([], false);
        var hasDefault = false;
        foreach (var branch in operation.Cases)
        {
            var branchInput = input;
            foreach (var clause in branch.Clauses)
            {
                hasDefault |= clause is IDefaultCaseClauseOperation;
                if (clause.Label is { } label)
                    branchInput = analysis.Transfers.At(label, branchInput);
            }
            result = FlowStateMerger.Merge(
                result,
                analysis.AnalyzeSequence(branch.Body, branchInput)
            );
        }
        if (!hasDefault)
            result = FlowStateMerger.Merge(result, input);
        return analysis.Transfers.At(operation.ExitLabel, result);
    }

    /// <summary>資源の取得と本体と全終了経路の解放の解析</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="operation">解析する using と await using</param>
    /// <param name="incoming">資源の取得より前の状態</param>
    /// <returns>本体の完了か本体の finally を通過した後に解放した状態</returns>
    private static FlowState AnalyzeUsing(
        ReachingLocalValueAnalysis analysis,
        IUsingOperation operation,
        FlowState incoming
    )
    {
        var acquired = analysis.AnalyzeOperation(operation.Resources, incoming);
        var completed = analysis.Transfers.AnalyzeDisposing(
            analysis,
            operation.Syntax.Span,
            operation.Body,
            acquired
        );
        analysis.Transfers.Throw(completed);
        return completed;
    }
}
