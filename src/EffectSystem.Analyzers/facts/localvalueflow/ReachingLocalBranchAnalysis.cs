using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>分岐 operation の到達状態解析</summary>
internal static class ReachingLocalBranchAnalysis
{
    /// <summary>分岐 operation の解析</summary>
    /// <param name="analysis">再帰解析の実行元</param>
    /// <param name="operation">分岐候補の operation</param>
    /// <param name="incoming">operation 直前の状態</param>
    /// <param name="beforePosition">解析を打ち切る構文位置</param>
    /// <param name="result">分岐後の到達状態</param>
    /// <returns>対応する分岐 operation なら true</returns>
    internal static bool TryAnalyze(
        ReachingLocalValueAnalysis analysis,
        IOperation operation,
        FlowState incoming,
        int beforePosition,
        out FlowState result)
    {
        switch (operation)
        {
            case IConditionalOperation conditional:
                result = AnalyzeConditional(
                    analysis,
                    conditional,
                    incoming,
                    beforePosition);
                return true;
            case ISwitchOperation switchOperation:
                result = AnalyzeSwitch(
                    analysis,
                    switchOperation,
                    incoming);
                return true;
            case IForLoopOperation forLoop:
                result = AnalyzeFor(analysis, forLoop, incoming);
                return true;
            case ILoopOperation loop:
                result = AnalyzeLoop(analysis, loop, incoming);
                return true;
            default:
                result = incoming;
                return false;
        }
    }

    /// <summary>conditional operation の解析</summary>
    /// <param name="analysis">再帰解析の実行元</param>
    /// <param name="operation">解析対象の conditional operation</param>
    /// <param name="incoming">operation 直前の状態</param>
    /// <param name="beforePosition">解析を打ち切る構文位置</param>
    /// <returns>conditional operation 直後の状態</returns>
    private static FlowState AnalyzeConditional(
        ReachingLocalValueAnalysis analysis,
        IConditionalOperation operation,
        FlowState incoming,
        int beforePosition)
    {
        if (operation.WhenTrue.Syntax.Span.Contains(beforePosition))
            return analysis.AnalyzeOperation(operation.WhenTrue, incoming);

        if (operation.WhenFalse?.Syntax.Span.Contains(beforePosition) == true)
        {
            return analysis.AnalyzeOperation(
                operation.WhenFalse,
                incoming);
        }

        var whenTrue =
            analysis.AnalyzeOperation(operation.WhenTrue, incoming.Copy());
        var whenFalse = operation.WhenFalse is { } alternative
            ? analysis.AnalyzeOperation(alternative, incoming.Copy())
            : incoming.Copy();
        return FlowStateMerger.Merge(whenTrue, whenFalse);
    }

    /// <summary>switch operation の解析</summary>
    /// <param name="analysis">再帰解析の実行元</param>
    /// <param name="operation">解析対象の switch operation</param>
    /// <param name="incoming">operation 直前の状態</param>
    /// <returns>switch operation 直後の状態</returns>
    private static FlowState AnalyzeSwitch(
        ReachingLocalValueAnalysis analysis,
        ISwitchOperation operation,
        FlowState incoming)
    {
        var switchInput =
            analysis.AnalyzeOperation(operation.Value, incoming);
        var result = new FlowState([], canContinue: false);
        var hasDefault = false;
        foreach (var switchCase in operation.Cases)
        {
            foreach (var clause in switchCase.Clauses)
                hasDefault |= clause is IDefaultCaseClauseOperation;
            result = FlowStateMerger.Merge(
                result,
                analysis.AnalyzeSequence(
                    switchCase.Body,
                    switchInput.Copy()));
        }

        return hasDefault
            ? result
            : FlowStateMerger.Merge(result, switchInput);
    }

    /// <summary>for operation の解析</summary>
    /// <param name="analysis">再帰解析の実行元</param>
    /// <param name="operation">解析対象の for operation</param>
    /// <param name="incoming">operation 直前の状態</param>
    /// <returns>for operation 直後の状態</returns>
    private static FlowState AnalyzeFor(
        ReachingLocalValueAnalysis analysis,
        IForLoopOperation operation,
        FlowState incoming)
    {
        var loopInput = analysis.AnalyzeSequence(
            operation.Before,
            incoming);
        if (operation.Condition is { } condition)
            loopInput = analysis.AnalyzeOperation(condition, loopInput);

        var afterIteration =
            analysis.AnalyzeOperation(operation.Body, loopInput.Copy());
        afterIteration = analysis.AnalyzeSequence(
            operation.AtLoopBottom,
            afterIteration);
        return FlowStateMerger.Merge(loopInput, afterIteration);
    }

    /// <summary>loop operation の解析</summary>
    /// <param name="analysis">再帰解析の実行元</param>
    /// <param name="operation">解析対象の loop operation</param>
    /// <param name="incoming">operation 直前の状態</param>
    /// <returns>loop operation 直後の状態</returns>
    private static FlowState AnalyzeLoop(
        ReachingLocalValueAnalysis analysis,
        ILoopOperation operation,
        FlowState incoming)
    {
        var afterIteration =
            analysis.AnalyzeOperation(operation.Body, incoming.Copy());
        return operation is
            IWhileLoopOperation { ConditionIsTop: false }
            ? afterIteration
            : FlowStateMerger.Merge(incoming, afterIteration);
    }
}
