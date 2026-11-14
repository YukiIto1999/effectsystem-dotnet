using EffectSystem.Analyzers.Facts.LocalValueFlow;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>演算子・変換・既定値・nullable の値の由来の評価</summary>
internal sealed partial class FlowValueEvaluator
{
    /// <summary>変換の値の由来の評価</summary>
    /// <param name="conversion">評価する変換</param>
    /// <returns>利用側の変換演算子の method の結果か nullable の欠如を扱った被演算子の由来</returns>
    private FlowValue EvaluateConversion(IConversionOperation conversion)
    {
        var viaMethod = ThroughOperator(conversion, conversion.OperatorMethod);
        if (viaMethod is not null)
            return viaMethod;

        if (
            conversion.Operand.ConstantValue is { HasValue: true, Value: null }
            && Model.Symbols.IsNullableDeadline(conversion.Type)
        )
        {
            return FlowValue.AbsentValue;
        }

        var operand = Evaluate(conversion.Operand);
        return
            Model.Symbols.IsNullableDeadline(conversion.Operand.Type)
            && !Model.Symbols.IsNullableDeadline(conversion.Type)
            ? operand.WithoutAbsent()
            : operand;
    }

    /// <summary>演算子の method が返す値の由来の評価</summary>
    /// <param name="operation">演算子か変換の operation</param>
    /// <param name="method">operation が呼ぶ演算子の method</param>
    /// <returns>組み込みか信頼する framework の値演算なら null となる source の要約の結果か未知の呼出しの結果</returns>
    private FlowValue? ThroughOperator(IOperation operation, IMethodSymbol? method)
    {
        if (
            method is null
            || method.MethodKind == MethodKind.BuiltinOperator
            || FrameworkCallFacts.CarriesValue(method)
        )
            return null;

        return Model.TryGetUnit(method, out var callee)
            ? Apply(callee, operation, method, CallArgument.Operands(operation, method))
            : Unknown(operation.Type);
    }

    /// <summary>既定値の式の由来の評価</summary>
    /// <param name="type">既定値の型</param>
    /// <returns>nullable な Deadline なら欠如で Deadline か型引数なら作り直した既定の Deadline となる値</returns>
    private FlowValue EvaluateDefault(ITypeSymbol? type)
    {
        if (Model.Symbols.IsNullableDeadline(type))
            return FlowValue.AbsentValue;

        return Model.Symbols.IsDeadline(type) || type is ITypeParameterSymbol
            ? FlowValue.DefaultDeadline
            : FlowValue.None;
    }

    /// <summary>定数の式が nullable な Deadline の欠如を表す判定</summary>
    /// <param name="operation">定数の値を持つ式</param>
    /// <returns>null を表し型が nullable な Deadline なら true</returns>
    private bool IsAbsentConstant(IOperation operation) =>
        operation.ConstantValue.Value is null && Model.Symbols.IsNullableDeadline(operation.Type);

    /// <summary>null なら右辺に置き換わる値の由来の評価</summary>
    /// <param name="existing">null でなければ残る左辺か合体代入の代入先</param>
    /// <param name="replacement">左辺が null のときだけ評価される右辺</param>
    /// <returns>左辺が null と証明できれば右辺の由来で、null でないと証明できれば左辺の由来で、証明できなければ欠如を除いた左辺と右辺の由来を合わせた値</returns>
    private FlowValue EvaluateCoalesce(IOperation existing, IOperation replacement) =>
        ReachingDefinitions.NullStateOf(existing) switch
        {
            NullState.Null => Evaluate(replacement),
            NullState.Present => Evaluate(existing),
            _ => Evaluate(existing).WithoutAbsent().Join(Evaluate(replacement)),
        };

    /// <summary>nullable の <c>GetValueOrDefault</c> が返す値の由来の評価</summary>
    /// <param name="invocation">評価する呼出し</param>
    /// <returns>欠如し得なければ値そのままで欠如し得れば存在する値に代替を合流した値</returns>
    private FlowValue EvaluateValueOrDefault(IInvocationOperation invocation)
    {
        var instance = Evaluate(invocation.Instance);
        if (!instance.MayBeAbsent)
            return instance;

        var alternative = invocation.Arguments.IsEmpty
            ? FlowValue.DefaultDeadline
            : Evaluate(invocation.Arguments[0].Value);
        return instance.WithoutAbsent().Join(alternative);
    }
}
