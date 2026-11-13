using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>呼出し先の要約を実引数の由来で置き換える評価</summary>
internal sealed partial class FlowValueEvaluator
{
    /// <summary>呼出し先の要約の値を実引数の由来で置き換えた値</summary>
    /// <param name="summary">呼出し先の要約</param>
    /// <param name="method">呼び出される method か delegate の呼出しで呼び出される匿名関数か演算子</param>
    /// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
    /// <param name="value">呼出し先の引数への依存を含む置き換える値</param>
    /// <returns>実引数の由来・同一性・導出元を取り込み呼出し先の引数への依存を除いた値</returns>
    internal FlowValue Substitute(
        UnitSummary summary,
        IMethodSymbol method,
        ImmutableArray<CallArgument> arguments,
        FlowValue value) =>
        Substitute(summary.Own, method, arguments, value);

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
            var own = Model.TryGetUnit(current.Method, out var factory) ? factory.OwnParameters : ParameterSet.Empty;
            result = evaluator.Substitute(own, current.Method, current.Arguments, result);
        }

        return result;
    }

    /// <summary>呼出し先自身の引数を実引数の由来で置き換えた値</summary>
    /// <param name="own">呼出し先自身の引数</param>
    /// <param name="method">呼び出される method か delegate の呼出しで呼び出される匿名関数か演算子</param>
    /// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
    /// <param name="value">呼出し先の引数への依存を含む置き換える値</param>
    /// <returns>実引数の由来・同一性・導出元を取り込み呼出し先の引数への依存を除いた値</returns>
    private FlowValue Substitute(
        ParameterSet own,
        IMethodSymbol method,
        ImmutableArray<CallArgument> arguments,
        FlowValue value) =>
        arguments
            .Select(argument => (Argument: argument, Parameter: DeadlineOperationFacts.ParameterOf(argument, method)))
            .Where(pair => pair.Parameter is not null && value.Depends.Contains(pair.Parameter))
            .Aggregate(
                value.WithoutOwn(own),
                (result, pair) => result.Join(BindArgument(value, pair.Parameter!, pair.Argument)));

    /// <summary>method の本体の引数が見える評価器</summary>
    /// <param name="method">本体を評価する method か getter</param>
    /// <returns>本体が無ければこの評価器となる本体の単位を評価する評価器</returns>
    private FlowValueEvaluator In(IMethodSymbol method) =>
        Model.TryGetUnit(method, out var scope) ? new FlowValueEvaluator(Model, scope) : this;

    /// <summary>delegate の呼出し結果の由来の評価</summary>
    /// <param name="invocation">評価する delegate の呼出し</param>
    /// <returns>解決できた全ての呼出し先の結果と呼び出した delegate 引数への依存と未解決の呼出しの未知の結果を合成した値</returns>
    private FlowValue EvaluateDelegate(IInvocationOperation invocation)
    {
        var targets = _delegates.Resolve(invocation.Instance);
        var arguments = CallArgument.From(invocation.Arguments);
        var resolved = targets.Targets
            .Aggregate(FlowValue.None, (value, target) => value.Join(ApplyTarget(target, arguments)));
        var through = Evaluate(invocation.Instance).Depends;
        if (through.Count > 0)
            return resolved.Join(InvokedParameterResult(arguments, through));

        return targets.Unresolved ? resolved.Join(Unknown(invocation.Type)) : resolved;
    }

    /// <summary>delegate 引数を呼び出した結果の由来の評価</summary>
    /// <param name="arguments">呼出しの実引数</param>
    /// <param name="through">呼び出した delegate 引数の集合</param>
    /// <returns>呼び出した delegate 引数への依存と渡した実引数の由来を持つ値</returns>
    private FlowValue InvokedParameterResult(ImmutableArray<CallArgument> arguments, ParameterSet through) =>
        EvaluateArguments(arguments).AsResult().Join(new FlowValue { Depends = through, Invoked = through });

    /// <summary>delegate の呼出し先の結果の由来の評価</summary>
    /// <param name="target">呼び出される method と束縛した受信側の式</param>
    /// <param name="arguments">呼出し側の式が不明なら空となる呼出しの実引数</param>
    /// <returns>Deadline の Remaining・framework の値演算・source の呼出し先の要約に従う由来</returns>
    private FlowValue ApplyTarget(DelegateTarget target, ImmutableArray<CallArgument> arguments)
    {
        var method = target.Method;
        var origin = target.Frame is null ? this : In(target.Frame.Method);
        FlowValue result;
        if (Model.Symbols.IsRemaining(method))
            result = origin.Evaluate(target.Instance).AsDerived();
        else if (FrameworkCallFacts.CarriesValue(method))
            result = origin.Evaluate(target.Instance).Join(EvaluateArguments(arguments));
        else
            result = Model.TryGetUnit(method, out var callee) ? Apply(callee, method, arguments) : FlowValue.None;

        return ThroughFrames(result, target.Frame);
    }

    /// <summary>source の呼出し先の戻り値の由来の評価</summary>
    /// <param name="callee">呼出し先の単位</param>
    /// <param name="method">呼び出される method か演算子</param>
    /// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
    /// <returns>呼出し先の要約の戻り値を実引数の由来で置き換えた値</returns>
    private FlowValue Apply(DeadlineUnit callee, IMethodSymbol method, ImmutableArray<CallArgument> arguments)
    {
        var summary = Model.SummaryOf(callee.Symbol);
        return Substitute(summary, method, arguments, summary.Return);
    }

    /// <summary>一つの実引数が置き換える引数への寄与</summary>
    /// <param name="value">呼出し先の引数への依存を含む置き換える値</param>
    /// <param name="parameter">置き換える呼出し先の引数</param>
    /// <param name="argument">呼出しの実引数か演算子の被演算子</param>
    /// <returns>実引数の由来と delegate 引数なら実引数が指す呼出し先の結果を合わせた値</returns>
    private FlowValue BindArgument(FlowValue value, IParameterSymbol parameter, CallArgument argument)
    {
        var bound = value.Bind(parameter, Evaluate(argument.Value));
        return value.Invoked.Contains(parameter) ? bound.Join(ApplyInvoked(argument.Value)) : bound;
    }

    /// <summary>helper が呼び出す delegate 引数に渡された実引数の呼出し結果</summary>
    /// <param name="delegateValue">delegate 引数へ渡された式</param>
    /// <returns>解決できた呼出し先の結果と呼出し側の delegate 引数への依存を合わせた値</returns>
    private FlowValue ApplyInvoked(IOperation delegateValue)
    {
        var through = Evaluate(delegateValue).Depends;
        var result = _delegates.Resolve(delegateValue).Targets
            .Aggregate(
                FlowValue.None,
                (value, target) => value.Join(ApplyTarget(target, ImmutableArray<CallArgument>.Empty)));
        return result.Join(new FlowValue { Depends = through, Invoked = through });
    }
}
