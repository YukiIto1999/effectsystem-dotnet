using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>式の値の Deadline 由来と Deadline の同一性と依存する引数の評価</summary>
/// <param name="model">要約と member の由来を保持する model</param>
/// <param name="unit">評価する式を含む単位</param>
internal sealed partial class FlowValueEvaluator(DeadlineFlowModel model, DeadlineUnit unit)
{
    /// <summary>同じ位置の同じ変数の評価の再入を打ち切る記録</summary>
    private readonly VisitGuard _guard = new();

    /// <summary>delegate の呼出し先の解決器</summary>
    private readonly DelegateTargetResolver _delegates = new(model, followCallSites: true);

    /// <summary>他の partial 宣言から使う要約と member の由来を保持する model</summary>
    /// <value>主コンストラクターで受け取った model</value>
    private DeadlineFlowModel Model => model;

    /// <summary>他の partial 宣言から使う評価する式を含む単位</summary>
    /// <value>主コンストラクターで受け取った単位</value>
    private DeadlineUnit Unit => unit;

    /// <summary>式の値の由来の評価</summary>
    /// <param name="operation">評価する式</param>
    /// <returns>Deadline からの導出と Deadline の同一性と引数への依存を表す値の由来</returns>
    internal FlowValue Evaluate(IOperation? operation)
    {
        if (operation is null)
            return FlowValue.None;

        if (operation.ConstantValue.HasValue)
            return IsAbsentConstant(operation) ? FlowValue.AbsentValue : FlowValue.None;

        switch (operation)
        {
            case IConversionOperation conversion:
                return EvaluateConversion(conversion);
            case IParenthesizedOperation parenthesized:
                return Evaluate(parenthesized.Operand);
            case IInvocationOperation invocation:
                return EvaluateInvocation(invocation);
            case IPropertyReferenceOperation property:
                return EvaluateProperty(property);
            case IFieldReferenceOperation field:
                return EvaluateField(field);
            case ILocalReferenceOperation local:
                return EvaluateVariable(local.Local, local);
            case IParameterReferenceOperation parameter:
                return EvaluateVariable(parameter.Parameter, parameter);
            case IDefaultValueOperation:
                return EvaluateDefault(operation.Type);
            default:
                return EvaluateComposite(operation);
        }
    }

    /// <summary>引数列の値の由来の合成</summary>
    /// <param name="arguments">評価する引数列</param>
    /// <returns>全ての引数の由来を合成した値</returns>
    internal FlowValue EvaluateArguments(ImmutableArray<CallArgument> arguments) =>
        arguments.Aggregate(
            FlowValue.None,
            (value, argument) => value.Join(Evaluate(argument.Value))
        );

    /// <summary>出所を特定できない式の由来</summary>
    /// <param name="type">式の型</param>
    /// <returns>Deadline を運び得る型なら出所不明の Deadline で他は由来を持たない値</returns>
    private FlowValue Unknown(ITypeSymbol? type) =>
        model.Symbols.IsDeadlineCarrier(type) ? FlowValue.Opaque : FlowValue.None;

    /// <summary>算術・選択・代入・構築による値の由来の評価</summary>
    /// <param name="operation">評価する式</param>
    /// <returns>オペランドの由来を合成した値</returns>
    private FlowValue EvaluateComposite(IOperation operation)
    {
        switch (operation)
        {
            case IBinaryOperation binary:
                return IsBoolean(binary.Type)
                    ? FlowValue.None
                    : ThroughOperator(binary, binary.OperatorMethod)
                        ?? Evaluate(binary.LeftOperand).Join(Evaluate(binary.RightOperand));
            case IUnaryOperation unary:
                return IsBoolean(unary.Type)
                    ? FlowValue.None
                    : ThroughOperator(unary, unary.OperatorMethod) ?? Evaluate(unary.Operand);
            case IConditionalOperation conditional:
                return Evaluate(conditional.WhenTrue).Join(Evaluate(conditional.WhenFalse));
            case ICoalesceOperation coalesce:
                return Evaluate(coalesce.Value).WithoutAbsent().Join(Evaluate(coalesce.WhenNull));
            case ICoalesceAssignmentOperation coalesced:
                return Evaluate(coalesced.Target).WithoutAbsent().Join(Evaluate(coalesced.Value));
            case IAwaitOperation awaited:
                return Evaluate(awaited.Operation);
            case ISimpleAssignmentOperation assignment:
                return Evaluate(assignment.Value);
            case ICompoundAssignmentOperation compound:
                return ThroughOperator(compound, compound.OperatorMethod)
                    ?? Evaluate(compound.Target).Join(Evaluate(compound.Value));
            case ISwitchExpressionOperation switchExpression:
                return switchExpression.Arms.Aggregate(
                    FlowValue.None,
                    (value, arm) => value.Join(Evaluate(arm.Value))
                );
            case IObjectCreationOperation creation:
                return EvaluateCreation(creation);
            case IWithOperation cloning:
                return EvaluateWith(cloning);
            default:
                return Unknown(operation.Type);
        }
    }

    /// <summary>型が真偽値である判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns>真偽値なら true</returns>
    private static bool IsBoolean(ITypeSymbol? type) =>
        type?.SpecialType == SpecialType.System_Boolean;

    /// <summary>構築式の値の由来の評価</summary>
    /// <param name="creation">評価する構築式</param>
    /// <returns>Deadline の構築なら材料の出所を引き継いだ Deadline で framework の値型なら引数の由来</returns>
    private FlowValue EvaluateCreation(IObjectCreationOperation creation)
    {
        var arguments = CallArgument.From(creation.Arguments);
        if (model.Symbols.IsDeadline(creation.Type))
            return EvaluateArguments(arguments).AsCreation();

        return FrameworkCallFacts.IsValueType(creation.Type)
            ? EvaluateArguments(arguments)
            : FlowValue.None;
    }

    /// <summary><c>with</c> 式で複製した値の由来の評価</summary>
    /// <param name="cloning">評価する <c>with</c> 式</param>
    /// <returns>複製元と初期化子の値の由来を合成した同一性を失った値</returns>
    private FlowValue EvaluateWith(IWithOperation cloning)
    {
        ImmutableArray<IOperation> initializers = cloning.Initializer?.Initializers ?? [];
        return initializers
            .OfType<ISimpleAssignmentOperation>()
            .Aggregate(
                Evaluate(cloning.Operand),
                (value, assignment) => value.Join(Evaluate(assignment.Value))
            )
            .AsCopy();
    }

    /// <summary>method 呼出しの結果の由来の評価</summary>
    /// <param name="invocation">評価する呼出し</param>
    /// <returns>Deadline の API・framework の演算・呼出し先の要約に従う由来</returns>
    private FlowValue EvaluateInvocation(IInvocationOperation invocation)
    {
        var method = invocation.TargetMethod;
        if (model.Symbols.IsRemaining(method))
            return Evaluate(invocation.Instance).AsDerived();

        if (model.Symbols.IsFromBudget(method))
            return EvaluateArguments(CallArgument.From(invocation.Arguments)).AsCreation();

        if (method.MethodKind == MethodKind.DelegateInvoke)
            return EvaluateDelegate(invocation);

        if (
            FrameworkCallFacts.IsNullable(method.ContainingType)
            && method.Name == "GetValueOrDefault"
        )
            return EvaluateValueOrDefault(invocation);

        if (FrameworkCallFacts.CarriesValue(method))
            return Evaluate(invocation.Instance)
                .Join(EvaluateArguments(CallArgument.From(invocation.Arguments)));

        return model.TryGetUnit(method, out var callee)
            ? Apply(callee, invocation, method, CallArgument.From(invocation.Arguments))
            : Unknown(invocation.Type);
    }

    /// <summary>field 参照の値の由来の評価</summary>
    /// <param name="reference">評価する field 参照</param>
    /// <returns>Deadline を運び得る型なら出所不明の Deadline で書込みで由来を得た field なら出所不明の Deadline 由来の遅延</returns>
    private FlowValue EvaluateField(IFieldReferenceOperation reference)
    {
        if (model.Symbols.IsDeadlineCarrier(reference.Field.Type))
            return FlowValue.Opaque;

        return model.IsMemberDerived(reference.Field) ? FlowValue.DerivedForeign : FlowValue.None;
    }

    /// <summary>property 参照の値の由来の評価</summary>
    /// <param name="reference">評価する property 参照</param>
    /// <returns><c>Deadline.At</c>・nullable の値・framework の値型の member・書込みで由来を得た property・getter の要約に従う由来</returns>
    private FlowValue EvaluateProperty(IPropertyReferenceOperation reference)
    {
        var property = reference.Property;
        if (model.Symbols.IsAt(property))
            return Evaluate(reference.Instance).AsDerived();

        if (FrameworkCallFacts.IsNullable(property.ContainingType) && property.Name == "Value")
            return Evaluate(reference.Instance).WithoutAbsent();

        if (FrameworkCallFacts.IsValueType(property.ContainingType))
            return Evaluate(reference.Instance);

        if (model.Symbols.IsDeadlineCarrier(property.Type))
            return FlowValue.Opaque;

        if (model.IsMemberDerived(property))
            return FlowValue.DerivedForeign;

        return property.GetMethod is { } getter && model.TryGetUnit(getter, out var callee)
            ? Apply(callee, reference, getter, ImmutableArray<CallArgument>.Empty)
            : FlowValue.None;
    }
}
