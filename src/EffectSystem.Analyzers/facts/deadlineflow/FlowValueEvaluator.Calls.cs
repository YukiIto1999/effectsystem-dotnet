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
    /// <param name="lexical">呼出し先を作った本体の呼出し文脈で根の本体で作られたか method なら null</param>
    /// <param name="value">呼出し先の引数への依存を含む置き換える値</param>
    /// <returns>実引数の由来・同一性・導出元を取り込み呼出し先の引数への依存を除いた値</returns>
    internal FlowValue Substitute(
        UnitSummary summary,
        IOperation call,
        IMethodSymbol method,
        ImmutableArray<CallArgument> arguments,
        DelegateFrame? lexical,
        FlowValue value
    ) =>
        Substitute(
            Model.TryGetUnit(method, out var calledUnit) ? calledUnit : null,
            summary.Own,
            new DelegateFrame(call, method, arguments, null, lexical),
            value
        );

    /// <summary>呼出し文脈が束縛する引数を実引数の由来で置き換えた値</summary>
    /// <param name="value">呼出し文脈の呼出し先の引数への依存を含む値</param>
    /// <param name="frame">値を返した呼出し先を含む本体の呼出し文脈で直接の呼出しなら null</param>
    /// <returns>caller と lexical から届く全ての呼出し先の引数を内側から外側へ実引数の由来へ置き換えた値</returns>
    internal FlowValue ThroughFrames(FlowValue value, DelegateFrame? frame)
    {
        var result = value;
        foreach (var current in DelegateFrame.SubstitutionOrder(frame))
        {
            var evaluator = current.Caller is null ? this : In(current.Caller.Method);
            var own = Model.TryGetUnit(current.Method, out var factory)
                ? factory.OwnParameters
                : ParameterSet.Empty;
            result = evaluator.Substitute(null, own, current, result);
        }

        return result;
    }

    /// <summary>呼出し先自身の引数を呼出しの実引数の由来で置き換えた値</summary>
    /// <param name="unit">置き換える値が要約そのものである呼出し先の単位で要約そのものでなければ null</param>
    /// <param name="own">呼出し先自身の引数</param>
    /// <param name="frame">実引数の式と呼出し先を持つ呼出し文脈</param>
    /// <param name="value">呼出し先の引数への依存を含む置き換える値</param>
    /// <returns>実引数の由来・同一性・導出元を取り込み呼出し先の引数への依存を除いた値</returns>
    private FlowValue Substitute(
        DeadlineUnit? unit,
        ParameterSet own,
        DelegateFrame frame,
        FlowValue value
    ) =>
        Substitute(
            new CallBinding(own, CallSite.Of(frame.Call), unit, frame, ActualsOf(frame, value)),
            value
        );

    /// <summary>呼出し先自身の引数を束縛した実引数の由来で置き換えた値</summary>
    /// <param name="binding">呼出し先自身の引数を実引数へ束縛する文脈</param>
    /// <param name="value">呼出し先の引数への依存と呼出しの記録を含む置き換える値</param>
    /// <returns>実引数の由来・同一性・導出元を取り込み渡された delegate への呼出しの結果を含み呼出し先の引数への依存を除いた値</returns>
    private FlowValue Substitute(CallBinding binding, FlowValue value)
    {
        var bound = binding
            .Actuals.Where(actual => value.Depends.Contains(actual.Parameter))
            .Aggregate(
                value.WithoutOwn(binding.Own),
                (result, actual) => result.Join(value.Bind(actual.Parameter, actual.Value))
            );
        return value.Calls.Count == 0 ? bound : bound.Join(ResolveCalls(binding, value));
    }

    /// <summary>置き換えに必要な引数へ束縛される実引数の評価</summary>
    /// <param name="frame">実引数の式と呼出し先を持つ呼出し文脈</param>
    /// <param name="value">呼出し先の引数への依存と呼出しの記録を含む置き換える値</param>
    /// <returns>値が参照する引数に対応する実引数だけの由来</returns>
    private ImmutableArray<ActualArgument> ActualsOf(DelegateFrame frame, FlowValue value)
    {
        var referenced = value.ReferencedParameters;
        return
        [
            .. frame
                .Arguments.Select(argument =>
                    (
                        Argument: argument,
                        Parameter: DeadlineOperationFacts.ParameterOf(argument, frame.Method)
                    )
                )
                .Where(pair => pair.Parameter is not null && referenced.Contains(pair.Parameter))
                .Select(pair => new ActualArgument(pair.Parameter!, Evaluate(pair.Argument.Value))),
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
        return Substitute(summary, call, method, arguments, null, summary.Return);
    }
}
