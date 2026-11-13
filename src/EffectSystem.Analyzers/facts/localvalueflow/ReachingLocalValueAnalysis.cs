using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>source の分岐先へ届く定義が増えなくなるまでの到達解析</summary>
/// <param name="target">追跡する変数か自身の storage</param>
/// <param name="beforePosition">評価前の状態を観測する構文位置</param>
internal sealed class ReachingLocalValueAnalysis(ISymbol target, int beforePosition)
{
    /// <summary>指定位置に届く状態の観測</summary>
    private readonly ReachingFlowQuery _query = new(beforePosition);

    /// <summary>分岐先と loop の戻り辺の到達状態</summary>
    /// <value>この解析だけが所有する合流点</value>
    internal ReachingControlTransfers Transfers { get; } = new();

    /// <summary>本体の開始状態</summary>
    /// <returns>引数だけが呼出し時の値を持つ状態</returns>
    internal FlowState StartState() => new([], true, target is IParameterSymbol);

    /// <summary>制御フローが保持する source 本体の解析</summary>
    /// <param name="controlFlowGraph">解析する本体の制御フロー</param>
    /// <returns>指定位置へ到達する source の値</returns>
    internal List<IOperation> Analyze(ControlFlowGraph controlFlowGraph) =>
        AnalyzeRoot(controlFlowGraph.OriginalOperation, StartState()).Values;

    /// <summary>本体内の分岐と反復の固定点での到達状態の解析</summary>
    /// <param name="root">解析する source 本体</param>
    /// <param name="incoming">本体の開始状態</param>
    /// <returns>指定位置か全正常終了へ届く状態</returns>
    internal FlowState AnalyzeRoot(IOperation root, FlowState incoming)
    {
        _query.Locate(root, Transfers);
        FlowState completed;
        do
        {
            Transfers.BeginPass();
            completed = AnalyzeOperation(root, incoming);
        } while (Transfers.Changed);
        return _query.Result(FlowStateMerger.Merge(completed, Transfers.Returns));
    }

    /// <summary>source operation の評価順序に従う状態の遷移</summary>
    /// <param name="operation">評価する operation</param>
    /// <param name="incoming">評価前の状態</param>
    /// <returns>次の operation へ進む経路の状態</returns>
    internal FlowState AnalyzeOperation(IOperation operation, FlowState incoming)
    {
        if (operation is ILabeledOperation label)
            incoming = Transfers.At(label.Label, incoming);
        _query.Observe(operation, incoming);
        if (IsSkippedFunction(operation))
            return incoming;
        var mayThrow = MayThrow(operation);
        if (mayThrow)
            Transfers.Throw(incoming);
        if (ReachingLocalBranchAnalysis.TryAnalyze(this, operation, incoming, out var branched))
            return branched;
        if (operation is ITryOperation guarded)
            return Transfers.AnalyzeTry(this, guarded, incoming);
        var state = incoming;
        foreach (var child in operation.ChildOperations)
            state = AnalyzeOperation(child, state);
        if (mayThrow && !ReferenceEquals(state, incoming))
            Transfers.Throw(state);
        if (operation is IBranchOperation or IReturnOperation)
        {
            Transfers.Depart(operation, state);
            return new FlowState([], false);
        }
        if (operation is IThrowOperation)
        {
            Transfers.Throw(state);
            return new FlowState([], false);
        }
        return Write(operation, state);
    }

    /// <summary>operation 自身が対象へ書き込む値の適用</summary>
    /// <param name="operation">書込み候補の operation</param>
    /// <param name="state">operation の operand の評価後の状態</param>
    /// <returns>対象へ書き込む operation なら書込み後の状態、それ以外は入力の状態</returns>
    internal FlowState Write(IOperation operation, FlowState state) =>
        state.CanContinue
        && ReachingLocalValueTransfer.TryApply(target, operation, state, out var written)
            ? written
            : state;

    /// <summary>分岐先のラベルを含む source operation 列の評価</summary>
    /// <param name="operations">評価する operation 列</param>
    /// <param name="incoming">列の先頭の状態</param>
    /// <returns>列の末尾まで進む状態</returns>
    internal FlowState AnalyzeSequence(ImmutableArray<IOperation> operations, FlowState incoming)
    {
        var state = incoming;
        foreach (var operation in operations)
            state = AnalyzeOperation(operation, state);
        return state;
    }

    /// <summary>現在の観測位置を含まない関数宣言の識別</summary>
    /// <param name="operation">評価する operation</param>
    /// <returns>作成時に実行しない関数本体なら true</returns>
    private bool IsSkippedFunction(IOperation operation) =>
        operation is IAnonymousFunctionOperation or ILocalFunctionOperation
        && !operation.Syntax.Span.Contains(beforePosition);

    /// <summary>例外経路にも operand の評価前と評価後の状態を渡す operation の識別</summary>
    /// <param name="operation">評価する operation</param>
    /// <returns>利用側の呼出しか失敗し得る値の評価なら true</returns>
    private static bool MayThrow(IOperation operation) =>
        operation
            is IInvocationOperation
                or IObjectCreationOperation
                or IPropertyReferenceOperation
                or IArrayElementReferenceOperation
                or IAwaitOperation
                or IConversionOperation
                or IBinaryOperation
                or IForEachLoopOperation;
}
