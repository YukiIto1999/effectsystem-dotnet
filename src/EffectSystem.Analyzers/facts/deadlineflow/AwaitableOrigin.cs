using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>framework の ValueTask 系の値が利用側の IValueTaskSource を包まないことの値の起源による証明</summary>
/// <param name="model">呼出し単位と変数への書込みを保持する model</param>
/// <remarks>
/// 起源の全ての経路を conjunction で確認する証明
/// 辿り中の変数の参照と method を再び辿る経路を新たな起源を持たないとして扱う循環の規則
/// </remarks>
internal sealed class AwaitableOrigin(DeadlineFlowModel model)
{
    /// <summary>await する式の値の起源の証明</summary>
    /// <param name="operand">await する式</param>
    /// <returns>全ての起源が framework だけで作られる値だと証明できた場合に true</returns>
    internal bool IsOperandProven(IOperation operand) => IsValueProven(operand, new Walk());

    /// <summary>暗黙に await される戻り値を返す method の戻り値の起源の証明</summary>
    /// <param name="producer">実行時に呼ばれる確定した method</param>
    /// <returns>全ての戻り値の起源が framework だけで作られる値だと証明できた場合に true</returns>
    internal bool IsProducerProven(IMethodSymbol producer) =>
        model.TryGetUnit(producer, out var unit) && ReturnsProven(producer, unit, new Walk());

    /// <summary>値の起源の証明</summary>
    /// <param name="value">起源を調べる式</param>
    /// <param name="walk">辿り中の変数の参照と method</param>
    /// <returns>default・確定した source の生成元・それらだけに到達する変数の合流なら true</returns>
    private bool IsValueProven(IOperation value, Walk walk) =>
        value switch
        {
            IParenthesizedOperation parenthesized => IsValueProven(parenthesized.Operand, walk),
            IConversionOperation { OperatorMethod: null } conversion => IsValueProven(
                conversion.Operand,
                walk
            ),
            IDefaultValueOperation => true,
            IConditionalOperation { WhenFalse: { } whenFalse } conditional => IsValueProven(
                conditional.WhenTrue,
                walk
            ) && IsValueProven(whenFalse, walk),
            ICoalesceOperation coalesce => IsValueProven(coalesce.Value, walk)
                && IsValueProven(coalesce.WhenNull, walk),
            ISwitchExpressionOperation switchExpression => switchExpression.Arms.All(arm =>
                IsValueProven(arm.Value, walk)
            ),
            IInvocationOperation invocation => IsCallProven(invocation.TargetMethod, walk),
            IPropertyReferenceOperation { Property.GetMethod: { } getter } => IsCallProven(
                getter,
                walk
            ),
            ILocalReferenceOperation local => IsVariableProven(local.Local, local, walk),
            IParameterReferenceOperation parameter => IsVariableProven(
                parameter.Parameter,
                parameter,
                walk
            ),
            _ => false,
        };

    /// <summary>呼出しの戻り値の起源の証明</summary>
    /// <param name="method">呼び出す method か property の getter</param>
    /// <param name="walk">辿り中の変数の参照と method</param>
    /// <returns>実行時の型で決まらない source の本体を持ち戻り値の起源を証明できた場合に true</returns>
    private bool IsCallProven(IMethodSymbol method, Walk walk) =>
        method.MethodKind != MethodKind.DelegateInvoke
        && !DeadlineOperationFacts.IsDispatched(method)
        && model.TryGetUnit(method, out var unit)
        && ReturnsProven(method, unit, walk);

    /// <summary>method の全ての戻り値の起源の証明</summary>
    /// <param name="method">戻り値を調べる method</param>
    /// <param name="unit">method の本体の単位</param>
    /// <param name="walk">辿り中の変数の参照と method</param>
    /// <returns>framework の builder が作る戻り値か全ての return の値の起源を証明できた場合に true</returns>
    private bool ReturnsProven(IMethodSymbol method, DeadlineUnit unit, Walk walk)
    {
        if (!walk.Producers.Add(method))
            return true;

        if (method.IsAsync)
            return AsyncMethodBuilders.UsesFrameworkBuilder(method);

        var hasReturn = false;
        foreach (var operation in unit.Operations())
        {
            if (
                operation
                    is not IReturnOperation
                    {
                        Kind: OperationKind.Return,
                        ReturnedValue: { } value
                    } returned
                || !ReferenceEquals(
                    DeadlineOperationFacts.EnclosingFunction(returned),
                    unit.Function
                )
            )
                continue;

            hasReturn = true;
            if (!IsValueProven(value, walk))
                return false;
        }

        return hasReturn;
    }

    /// <summary>変数の参照の位置へ到達する値の起源の証明</summary>
    /// <param name="variable">参照されるローカル変数か引数</param>
    /// <param name="reference">変数の参照</param>
    /// <param name="walk">辿り中の変数の参照と method</param>
    /// <returns>参照の別名でなく到達する全ての書込みの値の起源を証明でき呼出し時の引数の値が残らない場合に true</returns>
    /// <remarks>
    /// 参照渡し・複合代入・分解・入れ子の関数からの書込みでは全ての書込みを調べる規則
    /// 書込みの無い変数と引数の呼出し時の値を出所不明とする規則
    /// 参照の別名の変数は別名を通らない書込みが指す storage の値を読むため位置で追えず証明しない規則
    /// </remarks>
    private bool IsVariableProven(ISymbol variable, IOperation reference, Walk walk)
    {
        if (IsAlias(variable))
            return false;

        if (!walk.References.Add(reference))
            return true;

        var root = DeadlineOperationFacts.Topmost(reference);
        var writes = model.Writes.Of(root, variable);
        if (writes.Items.Count == 0)
            return false;

        if (writes.IsFlowInsensitiveAt(reference))
        {
            return variable is not IParameterSymbol
                && writes.Items.All(write =>
                    write.Flowable && write.Value is { } value && IsValueProven(value, walk)
                );
        }

        var reaching = ReachingDefinitions.BeforeOwnAssignment(
            variable,
            root,
            reference.Syntax.SpanStart
        );
        return !reaching.IncomingReaches
            && reaching.Values.Count > 0
            && reaching.Values.All(value => IsValueProven(value, walk));
    }

    /// <summary>変数が別の storage への参照の別名かの判定</summary>
    /// <param name="variable">参照されるローカル変数か引数</param>
    /// <returns>ref・out・in・ref readonly の引数か ref・ref readonly のローカル変数の場合に true</returns>
    private static bool IsAlias(ISymbol variable) =>
        variable
            is ILocalSymbol { RefKind: not RefKind.None }
                or IParameterSymbol { RefKind: not RefKind.None };

    /// <summary>一回の証明で辿り中の変数の参照と method の記録</summary>
    private sealed class Walk
    {
        /// <summary>辿り中の変数の参照</summary>
        /// <value>参照の operation の集合</value>
        internal HashSet<IOperation> References { get; } = [];

        /// <summary>戻り値を辿った method</summary>
        /// <value>method の symbol の集合</value>
        internal HashSet<ISymbol> Producers { get; } = new(SymbolEqualityComparer.Default);
    }
}
