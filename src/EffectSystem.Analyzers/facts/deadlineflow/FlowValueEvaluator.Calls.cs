using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>呼出し先の要約を実引数の由来で置き換える評価</summary>
internal sealed partial class FlowValueEvaluator
{
    /// <summary>呼出し先の要約の値を実引数の由来で置き換えた値</summary>
    /// <param name="summary">呼出し先の要約</param>
    /// <param name="call">要約を適用する呼出しか構築か演算子か getter の参照</param>
    /// <param name="method">呼び出される method か delegate の呼出しで呼び出される匿名関数か演算子</param>
    /// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
    /// <param name="value">呼出し先の引数への依存を含む置き換える値</param>
    /// <returns>実引数の由来・同一性・導出元を取り込み呼出し先の引数への依存を除いた値</returns>
    internal FlowValue Substitute(
        UnitSummary summary,
        IOperation call,
        IMethodSymbol method,
        ImmutableArray<CallArgument> arguments,
        FlowValue value
    ) => Substitute(summary.Own, call, method, arguments, value);

    /// <summary>factory の呼出しが束縛する引数を実引数の由来で置き換えた値</summary>
    /// <param name="value">factory の引数への依存を含む値</param>
    /// <param name="frame">値を返した factory の呼出し文脈で直接の呼出しなら null</param>
    /// <returns>最上位の呼出しの文脈までの全ての factory の引数を実引数の由来へ置き換えた値</returns>
    internal FlowValue ThroughFrames(FlowValue value, DelegateFrame? frame)
    {
        var result = value;
        for (var current = frame; current is not null; current = current.Caller)
        {
            var evaluator = current.Caller is null ? this : In(current.Caller.Method);
            var own = Model.TryGetUnit(current.Method, out var factory)
                ? factory.OwnParameters
                : ParameterSet.Empty;
            result = evaluator.Substitute(
                own,
                current.Call,
                current.Method,
                current.Arguments,
                result
            );
        }

        return result;
    }

    /// <summary>呼出し先自身の引数を呼出しの実引数の由来で置き換えた値</summary>
    /// <param name="own">呼出し先自身の引数</param>
    /// <param name="call">要約を適用する呼出しか構築か演算子か getter の参照</param>
    /// <param name="method">呼び出される method か delegate の呼出しで呼び出される匿名関数か演算子</param>
    /// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
    /// <param name="value">呼出し先の引数への依存を含む置き換える値</param>
    /// <returns>実引数の由来・同一性・導出元を取り込み呼出し先の引数への依存を除いた値</returns>
    private FlowValue Substitute(
        ParameterSet own,
        IOperation call,
        IMethodSymbol method,
        ImmutableArray<CallArgument> arguments,
        FlowValue value
    ) => Substitute(own, CallSite.Of(call), ActualsOf(method, arguments, value), value);

    /// <summary>呼出し先自身の引数を束縛した実引数の由来で置き換えた値</summary>
    /// <param name="own">呼出し先自身の引数</param>
    /// <param name="context">要約を適用する呼出しの文脈</param>
    /// <param name="actuals">呼出し先の引数へ束縛される実引数</param>
    /// <param name="value">呼出し先の引数への依存と呼出しの記録を含む置き換える値</param>
    /// <returns>実引数の由来・同一性・導出元を取り込み渡された delegate への呼出しの結果を含み呼出し先の引数への依存を除いた値</returns>
    private FlowValue Substitute(
        ParameterSet own,
        CallSite context,
        ImmutableArray<ActualArgument> actuals,
        FlowValue value
    )
    {
        var bound = actuals
            .Where(actual => value.Depends.Contains(actual.Parameter))
            .Aggregate(
                value.WithoutOwn(own),
                (result, actual) => result.Join(value.Bind(actual.Parameter, actual.Value))
            );
        return value.Calls.Count == 0
            ? bound
            : bound.Join(ResolveCalls(own, context, actuals, value));
    }

    /// <summary>置き換えに必要な引数へ束縛される実引数の評価</summary>
    /// <param name="method">呼び出される method か delegate の呼出しで呼び出される匿名関数か演算子</param>
    /// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
    /// <param name="value">呼出し先の引数への依存と呼出しの記録を含む置き換える値</param>
    /// <returns>値が参照する引数に対応する実引数だけの由来と式</returns>
    private ImmutableArray<ActualArgument> ActualsOf(
        IMethodSymbol method,
        ImmutableArray<CallArgument> arguments,
        FlowValue value
    )
    {
        var referenced = value.ReferencedParameters;
        return
        [
            .. arguments
                .Select(argument =>
                    (
                        Argument: argument,
                        Parameter: DeadlineOperationFacts.ParameterOf(argument, method)
                    )
                )
                .Where(pair => pair.Parameter is not null && referenced.Contains(pair.Parameter))
                .Select(pair => new ActualArgument(
                    pair.Parameter!,
                    Evaluate(pair.Argument.Value),
                    pair.Argument.Value
                )),
        ];
    }

    /// <summary>method の本体の引数が見える評価器</summary>
    /// <param name="method">本体を評価する method か getter</param>
    /// <returns>本体が無ければこの評価器となる本体の単位を評価する評価器</returns>
    private FlowValueEvaluator In(IMethodSymbol method) =>
        Model.TryGetUnit(method, out var scope) ? new FlowValueEvaluator(Model, scope) : this;

    /// <summary>source の呼出し先の戻り値の由来の評価</summary>
    /// <param name="callee">呼出し先の単位</param>
    /// <param name="call">要約を適用する呼出しか構築か演算子か getter の参照</param>
    /// <param name="method">呼び出される method か演算子</param>
    /// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
    /// <returns>呼出し先の要約の戻り値を実引数の由来で置き換えた値</returns>
    private FlowValue Apply(
        DeadlineUnit callee,
        IOperation call,
        IMethodSymbol method,
        ImmutableArray<CallArgument> arguments
    )
    {
        var summary = Model.SummaryOf(callee.Symbol);
        return Substitute(summary, call, method, arguments, summary.Return);
    }
}
