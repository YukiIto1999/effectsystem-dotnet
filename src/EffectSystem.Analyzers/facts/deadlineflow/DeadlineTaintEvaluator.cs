using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.LocalValueFlow.LocalValueFlowFacts;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>式の値が Deadline の <c>Remaining</c> か <c>At</c> から導かれるかの評価</summary>
/// <param name="model">要約と member の由来を保持する model</param>
/// <param name="unit">評価する式を含む単位</param>
internal sealed class DeadlineTaintEvaluator(DeadlineFlowModel model, DeadlineUnit unit)
{
    /// <summary>評価中のローカル変数。ループによる自己参照の打ち切りに使う</summary>
    private readonly HashSet<ILocalSymbol> _visiting = new(SymbolEqualityComparer.Default);

    /// <summary>delegate の呼出し先の解決器</summary>
    private readonly DelegateTargetResolver _delegates = new(model);

    /// <summary>本体の起点ごとの複合代入。ローカル変数ごとの再走査を避ける</summary>
    private readonly Dictionary<IOperation, List<ICompoundAssignmentOperation>> _compoundAssignments = new();

    /// <summary>式の値の由来の評価</summary>
    /// <param name="operation">評価する式</param>
    /// <returns>Deadline 由来かと、依存する引数の集合</returns>
    internal DeadlineTaint Evaluate(IOperation? operation)
    {
        if (operation is null || operation.ConstantValue.HasValue)
            return DeadlineTaint.None;

        switch (operation)
        {
            case IConversionOperation conversion:
                return Evaluate(conversion.Operand);
            case IParenthesizedOperation parenthesized:
                return Evaluate(parenthesized.Operand);
            case IInvocationOperation invocation:
                return EvaluateInvocation(invocation);
            case IPropertyReferenceOperation property:
                return EvaluateProperty(property);
            case IFieldReferenceOperation field:
                return model.IsMemberDerived(field.Field) ? DeadlineTaint.Derived : DeadlineTaint.None;
            case ILocalReferenceOperation local:
                return EvaluateLocal(local);
            case IParameterReferenceOperation parameter:
                return DeadlineTaint.OfParameter(unit.OrdinalOf(parameter.Parameter));
            default:
                return EvaluateComposite(operation);
        }
    }

    /// <summary>引数列の値の由来の合成</summary>
    /// <param name="arguments">評価する引数列</param>
    /// <returns>全ての引数の由来を合成した値</returns>
    internal DeadlineTaint EvaluateArguments(ImmutableArray<IArgumentOperation> arguments) =>
        arguments.Aggregate(DeadlineTaint.None, (taint, argument) => taint.Union(Evaluate(argument.Value)));

    /// <summary>算術、選択、代入、構築による値の由来の評価</summary>
    /// <param name="operation">評価する式</param>
    /// <returns>オペランドの由来を合成した値</returns>
    private DeadlineTaint EvaluateComposite(IOperation operation)
    {
        switch (operation)
        {
            case IBinaryOperation binary:
                return binary.Type?.SpecialType == SpecialType.System_Boolean
                    ? DeadlineTaint.None
                    : Evaluate(binary.LeftOperand).Union(Evaluate(binary.RightOperand));
            case IUnaryOperation unary:
                return unary.Type?.SpecialType == SpecialType.System_Boolean
                    ? DeadlineTaint.None
                    : Evaluate(unary.Operand);
            case IConditionalOperation conditional:
                return Evaluate(conditional.WhenTrue).Union(Evaluate(conditional.WhenFalse));
            case ICoalesceOperation coalesce:
                return Evaluate(coalesce.Value).Union(Evaluate(coalesce.WhenNull));
            case IAwaitOperation awaited:
                return Evaluate(awaited.Operation);
            case ISimpleAssignmentOperation assignment:
                return Evaluate(assignment.Value);
            case ICompoundAssignmentOperation compound:
                return Evaluate(compound.Target).Union(Evaluate(compound.Value));
            case ISwitchExpressionOperation switchExpression:
                return switchExpression.Arms.Aggregate(
                    DeadlineTaint.None, (taint, arm) => taint.Union(Evaluate(arm.Value)));
            case IObjectCreationOperation creation:
                return model.Symbols.IsDeadline(creation.Type) || FrameworkCallFacts.IsValueType(creation.Type)
                    ? EvaluateArguments(creation.Arguments)
                    : DeadlineTaint.None;
            case IWithOperation cloning:
                return EvaluateWith(cloning);
            default:
                return DeadlineTaint.None;
        }
    }

    /// <summary><c>with</c> 式で複製した値の由来の評価</summary>
    /// <param name="cloning">評価する <c>with</c> 式</param>
    /// <returns>複製元と初期化子の値の由来を合成した値</returns>
    private DeadlineTaint EvaluateWith(IWithOperation cloning)
    {
        var taint = Evaluate(cloning.Operand);
        foreach (var initializer in cloning.Initializer?.Initializers ?? [])
        {
            if (initializer is ISimpleAssignmentOperation assignment)
                taint = taint.Union(Evaluate(assignment.Value));
        }

        return taint;
    }

    /// <summary>method 呼出しの結果の由来の評価</summary>
    /// <param name="invocation">評価する呼出し</param>
    /// <returns>Deadline の API、framework の演算、呼出し先の要約に従う由来</returns>
    private DeadlineTaint EvaluateInvocation(IInvocationOperation invocation)
    {
        var method = invocation.TargetMethod;
        if (model.Symbols.IsRemaining(method))
            return DeadlineTaint.Derived;
        if (model.Symbols.IsFromBudget(method))
            return EvaluateArguments(invocation.Arguments);
        if (method.MethodKind == MethodKind.DelegateInvoke)
            return EvaluateDelegate(invocation);
        if (FrameworkCallFacts.CarriesValue(method))
            return Evaluate(invocation.Instance).Union(EvaluateArguments(invocation.Arguments));

        return model.TryGetUnit(method, out var callee)
            ? ApplyReturn(model.SummaryOf(callee.Symbol), invocation.Arguments)
            : DeadlineTaint.None;
    }

    /// <summary>delegate 呼出しの結果の由来の評価</summary>
    /// <param name="invocation">評価する delegate 呼出し</param>
    /// <returns>解決できた全ての呼出し先の結果の由来を合成した値</returns>
    private DeadlineTaint EvaluateDelegate(IInvocationOperation invocation)
    {
        var taint = DeadlineTaint.None;
        foreach (var target in _delegates.Resolve(invocation.Instance).Methods)
        {
            if (model.TryGetUnit(target, out var callee))
                taint = taint.Union(ApplyReturn(model.SummaryOf(callee.Symbol), invocation.Arguments));
            else if (FrameworkCallFacts.CarriesValue(target))
                taint = taint.Union(EvaluateArguments(invocation.Arguments));
        }

        return taint;
    }

    /// <summary>property 参照の値の由来の評価</summary>
    /// <param name="reference">評価する property 参照</param>
    /// <returns><c>Deadline.At</c>、framework の値型の member、書込みで由来を得た property、getter の要約に従う由来</returns>
    private DeadlineTaint EvaluateProperty(IPropertyReferenceOperation reference)
    {
        var property = reference.Property;
        if (model.Symbols.IsAt(property))
            return DeadlineTaint.Derived;
        if (FrameworkCallFacts.IsValueType(property.ContainingType))
            return Evaluate(reference.Instance);
        if (model.IsMemberDerived(property))
            return DeadlineTaint.Derived;

        return property.GetMethod is { } getter && model.TryGetUnit(getter, out var callee)
            ? ApplyReturn(model.SummaryOf(callee.Symbol), ImmutableArray<IArgumentOperation>.Empty)
            : DeadlineTaint.None;
    }

    /// <summary>ローカル変数の値の由来の評価</summary>
    /// <param name="reference">評価するローカル変数の参照</param>
    /// <returns>到達する定義値と複合代入の値の由来を合成した値</returns>
    private DeadlineTaint EvaluateLocal(ILocalReferenceOperation reference)
    {
        if (!_visiting.Add(reference.Local))
            return DeadlineTaint.None;

        try
        {
            var root = DeadlineOperationFacts.Topmost(reference);
            var taint = ReachingLocalValues(reference.Local, root, reference.Syntax.SpanStart)
                .Aggregate(DeadlineTaint.None, (current, value) => current.Union(Evaluate(value)));
            return CompoundAssignmentsTo(reference.Local, root)
                .Aggregate(taint, (current, compound) => current.Union(Evaluate(compound.Value)));
        }
        finally
        {
            _visiting.Remove(reference.Local);
        }
    }

    /// <summary>ローカル変数への複合代入の列挙</summary>
    /// <param name="local">代入先のローカル変数</param>
    /// <param name="root">ローカル変数を含む本体の起点</param>
    /// <returns>本体の中でローカル変数を更新する複合代入</returns>
    private IEnumerable<ICompoundAssignmentOperation> CompoundAssignmentsTo(ILocalSymbol local, IOperation root)
    {
        if (!_compoundAssignments.TryGetValue(root, out var compounds))
        {
            compounds = root.DescendantsAndSelf().OfType<ICompoundAssignmentOperation>().ToList();
            _compoundAssignments[root] = compounds;
        }

        return compounds.Where(compound =>
            OperationTraversalFacts.UnwrapConversionsAndParentheses(compound.Target) is ILocalReferenceOperation target &&
            SymbolEqualityComparer.Default.Equals(target.Local, local));
    }

    /// <summary>呼出し先の要約を実引数へ適用した戻り値の由来</summary>
    /// <param name="summary">呼出し先の要約</param>
    /// <param name="arguments">呼出しの実引数</param>
    /// <returns>引数によらない由来と、戻り値へ流れる引数の由来を合成した値</returns>
    private DeadlineTaint ApplyReturn(UnitSummary summary, ImmutableArray<IArgumentOperation> arguments)
    {
        var taint = summary.ReturnsDerived ? DeadlineTaint.Derived : DeadlineTaint.None;
        foreach (var argument in arguments)
        {
            if (argument.Parameter is { } parameter &&
                DeadlineTaint.Contains(summary.ReturnParameters, parameter.Ordinal))
            {
                taint = taint.Union(Evaluate(argument.Value));
            }
        }

        return taint;
    }
}
