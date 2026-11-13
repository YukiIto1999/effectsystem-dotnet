using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.LocalValueFlow.LocalValueFlowFacts;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>delegate 値が呼び出し得る method の解決</summary>
/// <param name="model">member の定義値と呼出し単位を保持する model</param>
/// <param name="followCallSites">呼出し元が渡した実引数も member と引数の定義値として辿る真偽</param>
internal sealed partial class DelegateTargetResolver(DeadlineFlowModel model, bool followCallSites)
{
    /// <summary>他の partial 宣言から使う member の定義値と呼出し単位を保持する model</summary>
    /// <value>主コンストラクターで受け取った model</value>
    private DeadlineFlowModel Model => model;

    /// <summary>他の partial 宣言から使う呼出し元の実引数を辿る真偽</summary>
    /// <value>主コンストラクターで受け取った真偽</value>
    private bool FollowCallSites => followCallSites;

    /// <summary>delegate 値から source で追跡できる呼出し先の収集</summary>
    /// <param name="value">呼び出す delegate 値</param>
    /// <param name="frame">値を含む本体の呼出し文脈で値の本体が評価の起点なら <c>null</c></param>
    /// <returns>未解決の値の有無を含む呼出し先の解決結果</returns>
    internal DelegateTargets Resolve(IOperation? value, DelegateFrame? frame = null)
    {
        var targets = new DelegateTargets();
        Collect(value, frame, targets, new DelegateVisits());
        return targets;
    }

    /// <summary>delegate 値の形に応じた呼出し先の再帰的な収集</summary>
    /// <param name="value">呼出し先を解決する delegate 値</param>
    /// <param name="frame">値を含む本体の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void Collect(
        IOperation? value,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        switch (value is null ? null : StripBuiltin(value))
        {
            case IDelegateCreationOperation creation:
                Collect(creation.Target, frame, targets, visits);
                break;
            case IAnonymousFunctionOperation function:
                targets.Targets.Add(new DelegateTarget(function.Symbol, null, frame));
                break;
            case IMethodReferenceOperation reference:
                targets.Targets.Add(
                    new DelegateTarget(reference.Method, reference.Instance, frame)
                );
                break;
            case ILocalReferenceOperation local:
                CollectLocal(local, frame, targets, visits);
                break;
            case IParameterReferenceOperation parameter:
                CollectParameter(parameter, frame, targets, visits);
                break;
            case IFieldReferenceOperation field:
                CollectMember(field.Field, false, targets, visits);
                break;
            case IPropertyReferenceOperation property:
                CollectProperty(property, frame, targets, visits);
                break;
            case IInvocationOperation invocation:
                CollectInvocation(invocation, frame, targets, visits);
                break;
            case IConversionOperation { OperatorMethod: { } conversionMethod } conversion:
                CollectOperator(conversion, conversionMethod, frame, targets, visits);
                break;
            case IBinaryOperation { OperatorMethod: { } binaryMethod } binary:
                CollectOperator(binary, binaryMethod, frame, targets, visits);
                break;
            case IUnaryOperation { OperatorMethod: { } unaryMethod } unary:
                CollectOperator(unary, unaryMethod, frame, targets, visits);
                break;
            case IConditionalOperation conditional:
                Collect(conditional.WhenTrue, frame, targets, visits);
                Collect(conditional.WhenFalse, frame, targets, visits);
                break;
            case ICoalesceOperation coalesce:
                Collect(coalesce.Value, frame, targets, visits);
                Collect(coalesce.WhenNull, frame, targets, visits);
                break;
            case ISwitchExpressionOperation switchExpression:
                foreach (var arm in switchExpression.Arms)
                    Collect(arm.Value, frame, targets, visits);

                break;
            default:
                targets.MarkUnresolved();
                break;
        }
    }

    /// <summary>括弧と組み込みの変換だけを外した delegate 値</summary>
    /// <param name="operation">外す対象の operation</param>
    /// <returns>利用側の変換演算子の呼出しは外さず残した operation</returns>
    private static IOperation StripBuiltin(IOperation operation)
    {
        var current = operation;
        while (true)
        {
            switch (current)
            {
                case IParenthesizedOperation parenthesized:
                    current = parenthesized.Operand;
                    break;
                case IConversionOperation conversion
                    when conversion.OperatorMethod
                        is null
                            or { MethodKind: MethodKind.BuiltinOperator }:
                    current = conversion.Operand;
                    break;
                default:
                    return current;
            }
        }
    }

    /// <summary>ローカル変数へ到達する delegate 値の収集</summary>
    /// <param name="reference">ローカル変数の参照</param>
    /// <param name="frame">参照を含む本体の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void CollectLocal(
        ILocalReferenceOperation reference,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        if (!visits.Add(reference.Local, frame))
            return;

        var values = ReachingLocalValues(
            reference.Local,
            DeadlineOperationFacts.Topmost(reference),
            reference.Syntax.SpanStart
        );
        if (values.Count == 0)
            targets.MarkUnresolved();

        foreach (var value in values)
            Collect(value, frame, targets, visits);
    }

    /// <summary>引数の参照が指す delegate 値の収集</summary>
    /// <param name="reference">引数の参照</param>
    /// <param name="frame">参照を含む本体の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void CollectParameter(
        IParameterReferenceOperation reference,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        var root = DeadlineOperationFacts.Topmost(reference);
        var writes = Model.Writes.Of(root, reference.Parameter);
        if (writes.Items.Count == 0)
        {
            CollectIncoming(reference.Parameter, frame, targets, visits);
            return;
        }

        if (!visits.Add(reference.Parameter, frame, reference.Syntax.SpanStart))
            return;

        if (writes.IsFlowInsensitiveAt(reference))
            CollectWrites(reference.Parameter, writes, frame, targets, visits);
        else
            CollectReaching(reference, root, frame, targets, visits);
    }

    /// <summary>本体の全ての書込みと呼出し時の値の収集</summary>
    /// <param name="parameter">書き込まれる引数</param>
    /// <param name="writes">引数への本体の全ての書込み</param>
    /// <param name="frame">参照を含む本体の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void CollectWrites(
        IParameterSymbol parameter,
        VariableWrites writes,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        for (var index = 0; index < writes.Items.Count; index++)
        {
            var write = writes.Items[index];
            if (write.Value is null)
                targets.MarkUnresolved();
            else
                Collect(write.Value, frame, targets, visits);
        }

        CollectIncoming(parameter, frame, targets, visits);
    }

    /// <summary>参照の位置へ到達する定義と残る呼出し時の値の収集</summary>
    /// <param name="reference">引数の参照</param>
    /// <param name="root">引数を含む本体の起点</param>
    /// <param name="frame">参照を含む本体の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void CollectReaching(
        IParameterReferenceOperation reference,
        IOperation root,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        var reaching = ReachingDefinitions.BeforeOwnAssignment(
            reference.Parameter,
            root,
            reference.Syntax.SpanStart
        );
        foreach (var value in reaching.Values)
            Collect(value, frame, targets, visits);

        if (reaching.IncomingReaches)
            CollectIncoming(reference.Parameter, frame, targets, visits);
        else if (reaching.Values.Count == 0)
            targets.MarkUnresolved();
    }

    /// <summary>引数へ呼出し時に渡された delegate 値の収集</summary>
    /// <param name="parameter">参照された引数</param>
    /// <param name="frame">参照を含む本体の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void CollectIncoming(
        IParameterSymbol parameter,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        if (frame?.BindingOf(parameter) is { } binding)
        {
            Collect(binding.Argument.Value, binding.Scope.Caller, targets, visits);
            return;
        }

        if (frame is not null)
            targets.NoteUnbound(parameter);

        CollectMember(parameter, false, targets, visits);
    }
}
