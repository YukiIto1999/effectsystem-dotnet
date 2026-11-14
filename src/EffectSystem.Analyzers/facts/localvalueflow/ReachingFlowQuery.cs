using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>source の評価位置へ届く状態の観測</summary>
/// <param name="position">観測する構文位置</param>
internal sealed class ReachingFlowQuery(int position)
{
    /// <summary>観測する最初の source operation</summary>
    private IOperation? _target;

    /// <summary>観測した経路の合流</summary>
    private FlowState _observed = new([], false);

    /// <summary>位置に対応する source operation</summary>
    /// <value>位置以降で最初に始まる operation で、位置が本体の末尾以降なら null</value>
    internal IOperation? Located => _target;

    /// <summary>位置に対応する source operation の選択</summary>
    /// <param name="operation">探索する本体か子の operation</param>
    /// <param name="transfers">同じ走査でラベルの所有者を登録する到達状態</param>
    internal void Locate(IOperation operation, ReachingControlTransfers transfers)
    {
        transfers.Index(operation);
        if (
            operation.Syntax.SpanStart >= position
            && (_target is null || operation.Syntax.SpanStart < _target.Syntax.SpanStart)
        )
            _target = operation;
        if (
            operation is IAnonymousFunctionOperation or ILocalFunctionOperation
            && !operation.Syntax.Span.Contains(position)
        )
            return;
        foreach (var child in operation.ChildOperations)
            Locate(child, transfers);
    }

    /// <summary>指定位置の直前に届く状態の記録</summary>
    /// <param name="operation">実行しようとする operation</param>
    /// <param name="state">評価前の状態</param>
    internal void Observe(IOperation operation, FlowState state)
    {
        if (ReferenceEquals(operation, _target))
            _observed = FlowStateMerger.Merge(_observed, state);
    }

    /// <summary>指定位置か本体の終了時点に届く状態</summary>
    /// <param name="exits">本体の全正常終了の状態</param>
    /// <returns>指定位置が本体末尾なら正常終了の状態か途中なら観測した状態</returns>
    internal FlowState Result(FlowState exits) => _target is null ? exits : _observed;
}
