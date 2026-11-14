using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.OperationTraversalFacts;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>本体内の変数と自身の member への値転送規則</summary>
internal static class ReachingLocalValueTransfer
{
    /// <summary>対象の変数への値転送</summary>
    /// <param name="target">解析対象の変数か自身の member</param>
    /// <param name="operation">転送候補の operation。合体代入は右辺を評価して代入する経路の転送だけを表す</param>
    /// <param name="incoming">operation の operand の評価後の状態</param>
    /// <param name="result">転送後の状態</param>
    /// <returns>対象の変数への転送なら true</returns>
    internal static bool TryApply(
        ISymbol target,
        IOperation operation,
        FlowState incoming,
        out FlowState result
    )
    {
        if (
            operation is IVariableDeclaratorOperation declarator
            && SymbolEqualityComparer.Default.Equals(declarator.Symbol, target)
        )
        {
            result = declarator.Initializer?.Value is { } initializer
                ? new FlowState(
                    [new ReachingDefinition(initializer, Present: false)],
                    incoming.CanContinue
                )
                : incoming;
            return true;
        }

        if (
            operation
                is IAssignmentOperation assignment
                    and (ISimpleAssignmentOperation or ICoalesceAssignmentOperation)
            && ReferencesTarget(target, assignment.Target)
        )
        {
            result = new FlowState(
                [new ReachingDefinition(assignment.Value, Present: false)],
                incoming.CanContinue
            );
            return true;
        }

        result = incoming;
        return false;
    }

    /// <summary>合体代入が対象の変数の null の有無で分ける二つの経路の合流</summary>
    /// <param name="nullness">合体代入の直前に対象の変数へ到達する定義値と開始時の値から証明した null の有無</param>
    /// <param name="skipped">代入先の評価後で右辺の評価前の状態</param>
    /// <param name="assigned">右辺を評価して代入した後の状態</param>
    /// <param name="oracle">定義値が参照する変数の null の有無を問い合わせる共有の問合せで、式の形だけから決めるなら null</param>
    /// <returns>null と証明できれば右辺を代入する経路だけ、null でないと証明できれば null でない値が残る経路だけ、決められなければ null でない値と null でないと確かめた開始時の値が残る経路と右辺を代入する経路の合流</returns>
    /// <remarks>
    /// null でない値が残る経路の定義値は、その経路で代入先が null でなかったので全て確認済みの定義値になる規則
    /// null でない値が残る経路では、null と確かめた開始時の値は届かず、null かもしれない開始時の値は確認済みになる規則
    /// </remarks>
    internal static FlowState Coalesce(
        NullState nullness,
        FlowState skipped,
        FlowState assigned,
        ReachingNullOracle? oracle
    )
    {
        if (nullness == NullState.Null)
            return assigned;

        var retained = new FlowState(
            ValueNullness.WithoutNull(skipped.Values, oracle),
            skipped.CanContinue,
            RetainedIncoming(skipped.Incoming)
        );
        return nullness == NullState.Present ? retained : FlowStateMerger.Merge(retained, assigned);
    }

    /// <summary>合体代入が代入先を null でないと確かめた経路に残る開始時の値の状態</summary>
    /// <param name="incoming">合体代入の直前の開始時の値の状態</param>
    /// <returns>null でないと確かめた状態か未確認の状態なら確認済みで、null と確かめた状態か届かない状態なら届かない状態</returns>
    private static IncomingState RetainedIncoming(IncomingState incoming) =>
        incoming is IncomingState.Present or IncomingState.Unfiltered
            ? IncomingState.Present
            : IncomingState.None;

    /// <summary>合体代入が対象でない変数の null の有無で分ける二つの経路の合流</summary>
    /// <param name="nullness">合体代入の直前に代入先の変数が null か null でないかの証明で、証明できなければ決められない状態</param>
    /// <param name="skipped">代入先の評価後で右辺の評価前の状態</param>
    /// <param name="assigned">右辺を評価して代入した後の状態</param>
    /// <returns>null と証明できれば右辺を評価した経路だけ、null でないと証明できれば右辺を評価しない経路だけ、決められなければ両方の経路の合流</returns>
    internal static FlowState CoalesceOther(
        NullState nullness,
        FlowState skipped,
        FlowState assigned
    ) =>
        nullness switch
        {
            NullState.Null => assigned,
            NullState.Present => skipped,
            _ => FlowStateMerger.Merge(skipped, assigned),
        };

    /// <summary>対象の変数の参照の判定</summary>
    /// <param name="target">解析対象の変数か自身の member</param>
    /// <param name="operation">参照候補の operation</param>
    /// <returns>対象の変数への参照なら true</returns>
    internal static bool ReferencesTarget(ISymbol target, IOperation operation)
    {
        operation = UnwrapConversionsAndParentheses(operation);

        return operation switch
        {
            ILocalReferenceOperation local => SymbolEqualityComparer.Default.Equals(
                local.Local,
                target
            ),
            IParameterReferenceOperation parameter => SymbolEqualityComparer.Default.Equals(
                parameter.Parameter,
                target
            ),
            IFieldReferenceOperation field when IsOwnReceiver(field.Instance) =>
                SymbolEqualityComparer.Default.Equals(field.Field.OriginalDefinition, target),
            IPropertyReferenceOperation property when IsOwnReceiver(property.Instance) =>
                SymbolEqualityComparer.Default.Equals(property.Property.OriginalDefinition, target),
            _ => false,
        };
    }

    /// <summary>他の instance への書込みを除く受信側の判定</summary>
    /// <param name="instance">member の受信側</param>
    /// <returns>static member か構築中の instance の member なら true</returns>
    private static bool IsOwnReceiver(IOperation? instance) =>
        instance
            is null
                or IInstanceReferenceOperation
                {
                    ReferenceKind: InstanceReferenceKind.ContainingTypeInstance
                };
}
