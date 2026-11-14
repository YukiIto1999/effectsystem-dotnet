using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>短絡評価と null による代替経路を持つ式の到達解析</summary>
internal static class ReachingExpressionBranches
{
    /// <summary>評価を省略し得る子の式を持つ operation の解析</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="operation">解析する式</param>
    /// <param name="incoming">式の評価前の状態</param>
    /// <param name="result">成立し得る経路の合流</param>
    /// <returns>代替経路を解析した場合に true</returns>
    internal static bool TryAnalyze(
        ReachingLocalValueAnalysis analysis,
        IOperation operation,
        FlowState incoming,
        out FlowState result
    )
    {
        switch (operation)
        {
            case IBinaryOperation
            {
                OperatorKind: BinaryOperatorKind.ConditionalAnd or BinaryOperatorKind.ConditionalOr
            } binary:
                result = AnalyzeShortCircuit(analysis, binary, incoming);
                return true;
            case ICoalesceAssignmentOperation assignment:
                result = AnalyzeCoalesceAssignment(analysis, assignment, incoming);
                return true;
            case ICoalesceOperation coalesce:
                result = AnalyzeOptional(analysis, coalesce.Value, coalesce.WhenNull, incoming);
                return true;
            case IConditionalAccessOperation access:
                result = AnalyzeOptional(analysis, access.Operation, access.WhenNotNull, incoming);
                return true;
            case ISwitchExpressionOperation selection:
                result = AnalyzeSwitch(analysis, selection, incoming);
                return true;
            default:
                result = incoming;
                return false;
        }
    }

    /// <summary>短絡する条件と右辺を評価する条件の解析</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="operation">短絡評価する二項演算</param>
    /// <param name="incoming">左辺の評価前の状態</param>
    /// <returns>右辺を評価する経路と省略する経路の合流</returns>
    private static FlowState AnalyzeShortCircuit(
        ReachingLocalValueAnalysis analysis,
        IBinaryOperation operation,
        FlowState incoming
    )
    {
        var left = analysis.AnalyzeOperation(operation.LeftOperand, incoming);
        var continuesWhen = operation.OperatorKind == BinaryOperatorKind.ConditionalAnd;
        var right = ReachingLoopAnalysis.CanChoose(operation.LeftOperand, continuesWhen)
            ? analysis.AnalyzeOperation(operation.RightOperand, left)
            : new FlowState([], false);
        return ReachingLoopAnalysis.CanChoose(operation.LeftOperand, !continuesWhen)
            ? FlowStateMerger.Merge(left, right)
            : right;
    }

    /// <summary>先行する値と条件付きで評価する式の解析</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="first">必ず評価する先行式</param>
    /// <param name="optional">条件によって評価する式</param>
    /// <param name="incoming">先行式の評価前の状態</param>
    /// <returns>後続式を評価する経路と省略する経路の合流</returns>
    private static FlowState AnalyzeOptional(
        ReachingLocalValueAnalysis analysis,
        IOperation first,
        IOperation optional,
        FlowState incoming
    )
    {
        var evaluated = analysis.AnalyzeOperation(first, incoming);
        return FlowStateMerger.Merge(evaluated, analysis.AnalyzeOperation(optional, evaluated));
    }

    /// <summary>代入先の評価後に右辺の評価と代入を条件付きで行う合体代入の解析</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="operation">解析する合体代入</param>
    /// <param name="incoming">代入先の評価前の状態</param>
    /// <returns>右辺を評価して代入する経路と代入先の値が残り右辺を省略する経路の合流</returns>
    private static FlowState AnalyzeCoalesceAssignment(
        ReachingLocalValueAnalysis analysis,
        ICoalesceAssignmentOperation operation,
        FlowState incoming
    )
    {
        var skipped = analysis.AnalyzeOperation(operation.Target, incoming);
        var evaluated = analysis.AnalyzeOperation(operation.Value, skipped);
        return FlowStateMerger.Merge(skipped, analysis.Write(operation, evaluated));
    }

    /// <summary>switch 式の各 arm の到達状態の解析</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="operation">解析する switch 式</param>
    /// <param name="incoming">入力の評価前の状態</param>
    /// <returns>値を返す arm の終了状態の合流</returns>
    private static FlowState AnalyzeSwitch(
        ReachingLocalValueAnalysis analysis,
        ISwitchExpressionOperation operation,
        FlowState incoming
    )
    {
        var input = analysis.AnalyzeOperation(operation.Value, incoming);
        var result = new FlowState([], false);
        foreach (var arm in operation.Arms)
        {
            var guarded = arm.Guard is { } guard ? analysis.AnalyzeOperation(guard, input) : input;
            result = FlowStateMerger.Merge(result, analysis.AnalyzeOperation(arm.Value, guarded));
            input = FlowStateMerger.Merge(input, guarded);
        }
        return result;
    }
}
