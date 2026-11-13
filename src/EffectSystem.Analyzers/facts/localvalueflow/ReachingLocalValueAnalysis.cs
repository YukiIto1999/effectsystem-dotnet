using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>指定位置へ到達するローカル変数か引数の値の制御フロー解析</summary>
/// <param name="target">解析対象のローカル変数か引数</param>
/// <param name="beforePosition">解析を打ち切る構文位置</param>
internal sealed class ReachingLocalValueAnalysis(
    ISymbol target,
    int beforePosition)
{
    /// <summary>現在の例外領域が収集する throw 状態</summary>
    private readonly Stack<List<FlowState>> _throwCollectors = new();

    /// <summary>解析の開始状態</summary>
    /// <returns>引数なら呼出し時の値が届く値を持たない状態</returns>
    internal FlowState StartState() =>
        new([], canContinue: true, incomingReaches: target is IParameterSymbol);

    /// <summary>指定位置へ到達する値の解析</summary>
    /// <param name="controlFlowGraph">解析対象の制御フローグラフ</param>
    /// <returns>指定位置へ到達する operation の一覧</returns>
    internal List<IOperation> Analyze(ControlFlowGraph controlFlowGraph) =>
        AnalyzeOperation(
            controlFlowGraph.OriginalOperation,
            StartState()).Values;

    /// <summary>operation の到達状態解析</summary>
    /// <param name="operation">解析対象の operation</param>
    /// <param name="incoming">operation 直前の状態</param>
    /// <returns>operation 直後の状態</returns>
    [SuppressMessage(
        "Critical Code Smell",
        "S3776",
        Justification = "基線台帳 docs/conformance-baseline.json の S3776-003(複雑さ 23)。operation の種類ごとの到達状態の遷移を一つの分岐列で処理")]
    internal FlowState AnalyzeOperation(
        IOperation operation,
        FlowState incoming)
    {
        if (operation.Syntax.SpanStart >= beforePosition)
            return incoming;

        if (operation is IAnonymousFunctionOperation anonymous)
        {
            return anonymous.Syntax.Span.Contains(beforePosition)
                ? AnalyzeOperation(anonymous.Body, incoming)
                : incoming;
        }

        if (operation is ILocalFunctionOperation localFunction)
        {
            return localFunction.Syntax.Span.Contains(beforePosition) &&
                localFunction.Body is { } body
                ? AnalyzeOperation(body, incoming)
                : incoming;
        }

        if (ReachingLocalValueTransfer.TryApply(
                target,
                operation,
                incoming,
                out var transferred))
        {
            return transferred;
        }

        if (operation is IThrowOperation &&
            !operation.Syntax.Span.Contains(beforePosition))
        {
            if (_throwCollectors.Count > 0)
                _throwCollectors.Peek().Add(incoming.Copy());
            return new FlowState([], canContinue: false);
        }

        if (operation is IReturnOperation &&
            !operation.Syntax.Span.Contains(beforePosition))
        {
            return new FlowState([], canContinue: false);
        }

        if (ReachingLocalBranchAnalysis.TryAnalyze(
                this,
                operation,
                incoming,
                beforePosition,
                out var branched))
        {
            return branched;
        }

        if (operation is ITryOperation tryOperation)
            return AnalyzeTry(tryOperation, incoming);

        var state = incoming;
        foreach (var child in operation.ChildOperations)
        {
            if (child.Syntax.SpanStart >= beforePosition)
                continue;
            if (!state.CanContinue)
                break;
            state = AnalyzeOperation(child, state);
        }

        return state;
    }

    /// <summary>operation 列の到達状態解析</summary>
    /// <param name="operations">解析対象の operation 列</param>
    /// <param name="incoming">先頭 operation 直前の状態</param>
    /// <returns>末尾 operation 直後の状態</returns>
    internal FlowState AnalyzeSequence(
        ImmutableArray<IOperation> operations,
        FlowState incoming)
    {
        var state = incoming;
        foreach (var operation in operations)
        {
            if (!state.CanContinue ||
                operation.Syntax.SpanStart >= beforePosition)
            {
                break;
            }

            state = AnalyzeOperation(operation, state);
        }

        return state;
    }

    /// <summary>try operation の到達状態解析</summary>
    /// <param name="operation">解析対象の try operation</param>
    /// <param name="incoming">try operation 直前の状態</param>
    /// <returns>try operation 直後の状態</returns>
    private FlowState AnalyzeTry(
        ITryOperation operation,
        FlowState incoming)
    {
        var thrown = new List<FlowState>();
        _throwCollectors.Push(thrown);
        var bodyResult = AnalyzeOperation(operation.Body, incoming.Copy());
        _throwCollectors.Pop();

        var result = bodyResult;
        if (!operation.Catches.IsEmpty)
        {
            var catchInput = incoming.Copy();
            foreach (var thrownState in thrown)
                catchInput = FlowStateMerger.Merge(catchInput, thrownState);
            foreach (var catchClause in operation.Catches)
            {
                result = FlowStateMerger.Merge(
                    result,
                    AnalyzeOperation(
                        catchClause.Handler,
                        catchInput.Copy()));
            }
        }

        return operation.Finally is { } finallyBlock
            ? AnalyzeOperation(finallyBlock, result)
            : result;
    }
}
