using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>delegate 引数の呼出しへ渡した実引数を呼出し箇所ごとに呼出し先へ束縛する評価</summary>
internal sealed partial class FlowValueEvaluator
{
    /// <summary>delegate の呼出し結果の由来の評価</summary>
    /// <param name="invocation">評価する delegate の呼出し</param>
    /// <returns>解決できた全ての呼出し先の結果と呼び出した delegate 引数の呼出しと未解決の呼出しの未知の結果を合成した値</returns>
    private FlowValue EvaluateDelegate(IInvocationOperation invocation) =>
        Invoke(
            CallSite.Of(invocation),
            _delegates.Resolve(invocation.Instance),
            Evaluate(invocation.Instance).Depends,
            FlowsOf(invocation.TargetMethod, CallArgument.From(invocation.Arguments)),
            invocation.Type
        );

    /// <summary>delegate の呼出しが渡した実引数に対する結果の由来の合成</summary>
    /// <param name="site">呼出しの箇所</param>
    /// <param name="targets">呼出しが起動し得る呼出し先</param>
    /// <param name="through">呼び出す delegate 値が依存する呼出し元の引数</param>
    /// <param name="flows">呼出しの位置順の実引数の由来</param>
    /// <param name="resultType">呼出しの結果の型</param>
    /// <returns>実引数を束縛した呼出し先ごとの結果と依存する引数の呼出しの記録と未解決の呼出しの未知の結果を合成した値</returns>
    private FlowValue Invoke(
        CallSite site,
        DelegateTargets targets,
        ParameterSet through,
        ImmutableArray<FlowValue> flows,
        ITypeSymbol? resultType
    )
    {
        var resolved = targets.Targets.Aggregate(
            FlowValue.None,
            (value, target) => value.Join(ApplyTarget(target, site, flows))
        );
        if (through.Count > 0)
            return resolved.Join(FlowValue.OfInvokedCall(site, through, flows));

        return targets.Unresolved ? resolved.Join(Unknown(resultType)) : resolved;
    }

    /// <summary>呼出しの実引数の位置順の由来の評価</summary>
    /// <param name="method">呼び出される delegate の Invoke か method</param>
    /// <param name="arguments">呼出しの実引数</param>
    /// <returns>引数の位置ごとの実引数の由来で対応する実引数が無い位置は由来なしとなる配列</returns>
    private ImmutableArray<FlowValue> FlowsOf(
        IMethodSymbol method,
        ImmutableArray<CallArgument> arguments
    )
    {
        var flows = ImmutableArray.CreateBuilder<FlowValue>(method.Parameters.Length);
        for (var index = 0; index < method.Parameters.Length; index++)
            flows.Add(FlowValue.None);

        foreach (var argument in arguments)
        {
            if (argument.Parameter is { } parameter)
                flows[parameter.Ordinal] = flows[parameter.Ordinal].Join(Evaluate(argument.Value));
        }

        return flows.MoveToImmutable();
    }

    /// <summary>delegate の呼出し先の結果の由来の評価</summary>
    /// <param name="target">呼び出される method と束縛した受信側の式</param>
    /// <param name="context">呼出し先の要約を適用する呼出しの箇所</param>
    /// <param name="flows">呼出しの位置順の実引数の由来</param>
    /// <returns>Deadline の Remaining・framework の値演算・source の呼出し先の要約に従う由来</returns>
    private FlowValue ApplyTarget(
        DelegateTarget target,
        CallSite context,
        ImmutableArray<FlowValue> flows
    )
    {
        var method = target.Method;
        var origin = target.Frame is null ? this : In(target.Frame.Method);
        FlowValue result;
        if (Model.Symbols.IsRemaining(method))
            result = origin.Evaluate(target.Instance).AsDerived();
        else if (FrameworkCallFacts.CarriesValue(method))
            result = flows.Aggregate(
                origin.Evaluate(target.Instance),
                (value, flow) => value.Join(flow)
            );
        else
            result = Model.TryGetUnit(method, out var callee)
                ? ApplyFlows(callee, method, context, flows)
                : FlowValue.None;

        return ThroughFrames(result, target.Frame);
    }

    /// <summary>実引数の由来を引数へ束縛した source の呼出し先の戻り値の由来</summary>
    /// <param name="callee">呼出し先の単位</param>
    /// <param name="method">呼び出される method</param>
    /// <param name="context">呼出し先の要約を適用する呼出しの箇所</param>
    /// <param name="flows">呼出しの位置順の実引数の由来</param>
    /// <returns>呼出し先の要約の戻り値を実引数の由来で置き換えた値</returns>
    private FlowValue ApplyFlows(
        DeadlineUnit callee,
        IMethodSymbol method,
        CallSite context,
        ImmutableArray<FlowValue> flows
    )
    {
        var summary = Model.SummaryOf(callee.Symbol);
        ImmutableArray<ActualArgument> actuals =
        [
            .. method
                .Parameters.Take(flows.Length)
                .Select((parameter, index) => new ActualArgument(parameter, flows[index], null)),
        ];
        return Substitute(summary.Own, context, actuals, summary.Return);
    }

    /// <summary>実引数として渡された delegate への呼出し結果の由来</summary>
    /// <param name="site">要約を適用した後の呼出しの箇所</param>
    /// <param name="callback">delegate 引数へ渡された実引数</param>
    /// <param name="flows">呼出しの位置順の実引数の由来</param>
    /// <returns>実引数の delegate が式として分かれば解決できた呼出し先の結果と依存する引数の呼出しの記録を合わせた値</returns>
    private FlowValue InvokeActual(
        CallSite site,
        ActualArgument callback,
        ImmutableArray<FlowValue> flows
    )
    {
        var targets = callback.Operation is null
            ? UnresolvedTargets()
            : _delegates.Resolve(callback.Operation);
        var invoke = (callback.Parameter.Type as INamedTypeSymbol)?.DelegateInvokeMethod;
        return Invoke(site, targets, callback.Value.Depends, flows, invoke?.ReturnType);
    }

    /// <summary>式が分からない delegate 値の呼出し先</summary>
    /// <returns>解決できない値を含む呼出し先の集合</returns>
    private static DelegateTargets UnresolvedTargets()
    {
        var targets = new DelegateTargets();
        targets.MarkUnresolved();
        return targets;
    }

    /// <summary>delegate 引数に対応する実引数</summary>
    /// <param name="actuals">呼出しの実引数</param>
    /// <param name="parameter">呼出し先の delegate 引数</param>
    /// <returns>束縛されていなければ <c>null</c> となる実引数</returns>
    private static ActualArgument? ActualFor(
        ImmutableArray<ActualArgument> actuals,
        IParameterSymbol parameter
    ) =>
        actuals
            .Where(actual =>
                SymbolEqualityComparer.Default.Equals(
                    actual.Parameter.OriginalDefinition,
                    parameter.OriginalDefinition
                )
            )
            .Select(actual => (ActualArgument?)actual)
            .FirstOrDefault();
}
