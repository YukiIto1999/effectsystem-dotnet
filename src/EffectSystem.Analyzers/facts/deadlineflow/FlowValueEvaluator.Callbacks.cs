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
    private FlowValue EvaluateDelegate(IInvocationOperation invocation)
    {
        var operands = CallArgument.From(invocation.Arguments);
        var call = new DelegateCall(
            CallSite.Of(invocation),
            FlowsOf(invocation.TargetMethod, operands),
            new CallOrigin(operands, null)
        );
        return Invoke(
            call,
            _delegates.Resolve(invocation.Instance),
            Evaluate(invocation.Instance).Depends,
            invocation.Type
        );
    }

    /// <summary>delegate の呼出しが渡した実引数に対する結果の由来の合成</summary>
    /// <param name="call">呼出しの箇所と実引数の由来と実引数の式</param>
    /// <param name="targets">呼出しが起動し得る呼出し先</param>
    /// <param name="through">呼び出す delegate 値が依存する呼出し元の引数</param>
    /// <param name="resultType">呼出しの結果の型</param>
    /// <returns>実引数を束縛した呼出し先ごとの結果と依存する引数の呼出しの記録と未解決の呼出しの未知の結果を合成した値</returns>
    private FlowValue Invoke(
        DelegateCall call,
        DelegateTargets targets,
        ParameterSet through,
        ITypeSymbol? resultType
    )
    {
        var resolved = targets.Captured.Aggregate(
            targets.Targets.Aggregate(
                FlowValue.None,
                (value, target) => value.Join(ApplyTarget(target, call))
            ),
            (value, captured) => value.Join(CarriedBy(captured))
        );
        if (through.Count > 0)
            return resolved.Join(
                FlowValue.OfInvokedCall(call.Site, through, call.Flows, call.Origin)
            );

        if (targets.Indeterminate)
            return resolved
                .Join(FlowValue.OfOpaqueCall(call.Site, call.Flows))
                .Join(Unknown(resultType));

        return targets.Unresolved ? resolved.Join(Unknown(resultType)) : resolved;
    }

    /// <summary>追跡を打ち切った呼出しが返す delegate が捕捉し得る実引数の由来の評価</summary>
    /// <param name="captured">打ち切った呼出しの実引数と文脈</param>
    /// <returns>実引数の由来を引き継ぎ同一性を失った値で文脈の呼出し元の引数への依存まで置き換えたもの</returns>
    private FlowValue CarriedBy(CapturedInputs captured)
    {
        var origin = captured.Frame is null ? this : In(captured.Frame.Method);
        return ThroughFrames(
            origin.EvaluateArguments(captured.Arguments).AsResult(),
            captured.Frame
        );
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
    /// <param name="call">呼出しの箇所と実引数の由来と実引数の式</param>
    /// <returns>Deadline の Remaining・framework の値演算・source の呼出し先の要約に従う由来</returns>
    private FlowValue ApplyTarget(DelegateTarget target, DelegateCall call)
    {
        var method = target.Method;
        var origin = target.Frame is null ? this : In(target.Frame.Method);
        FlowValue result;
        if (Model.Symbols.IsRemaining(method))
            result = origin.Evaluate(target.Instance).AsDerived();
        else if (FrameworkCallFacts.CarriesValue(method))
            result = call.Flows.Aggregate(
                origin.Evaluate(target.Instance),
                (value, flow) => value.Join(flow)
            );
        else
            result = Model.TryGetUnit(method, out var callee)
                ? ApplyFlows(callee, method, call, target.Frame)
                : FlowValue.None;

        return ThroughFrames(result, target.Frame);
    }

    /// <summary>実引数の由来を引数へ束縛した source の呼出し先の戻り値の由来</summary>
    /// <param name="callee">呼出し先の単位</param>
    /// <param name="method">呼び出される method</param>
    /// <param name="call">呼出しの箇所と実引数の由来と実引数の式</param>
    /// <param name="lexical">呼出し先を作った本体の呼出し文脈で根の本体で作られたか method なら null</param>
    /// <returns>呼出し先の要約の戻り値を実引数の由来で置き換え実引数の delegate を呼出し先の本体の呼出しへ束縛した値</returns>
    private FlowValue ApplyFlows(
        DeadlineUnit callee,
        IMethodSymbol method,
        DelegateCall call,
        DelegateFrame? lexical
    )
    {
        var summary = Model.SummaryOf(callee.Symbol);
        ImmutableArray<ActualArgument> actuals =
        [
            .. method
                .Parameters.Take(call.Flows.Length)
                .Select((parameter, index) => new ActualArgument(parameter, call.Flows[index])),
        ];
        return Substitute(
            new CallBinding(
                summary.Own,
                call.Site,
                callee,
                call.FrameFor(method, lexical),
                actuals
            ),
            summary.Return
        );
    }

    /// <summary>実引数として渡された delegate への呼出し結果の由来</summary>
    /// <param name="call">要約を適用した後の呼出しの箇所と実引数の由来と実引数の式</param>
    /// <param name="callback">delegate 引数へ渡された実引数</param>
    /// <param name="binding">呼出し先自身の引数を実引数へ束縛する文脈</param>
    /// <returns>実引数の delegate が式として分かれば解決できた呼出し先の結果と依存する引数の呼出しの記録を合わせた値</returns>
    private FlowValue InvokeActual(DelegateCall call, ActualArgument callback, CallBinding binding)
    {
        var invoke = (callback.Parameter.Type as INamedTypeSymbol)?.DelegateInvokeMethod;
        return Invoke(
            call,
            CallableOf(callback.Parameter, call, binding),
            callback.Value.Depends,
            invoke?.ReturnType
        );
    }

    /// <summary>delegate 引数へ渡された実引数の呼出し先の解決</summary>
    /// <param name="parameter">呼出し先の delegate 引数</param>
    /// <param name="call">要約を適用した後の呼出しの箇所と実引数の由来と実引数の式</param>
    /// <param name="binding">呼出し先自身の引数を実引数へ束縛する文脈</param>
    /// <returns>実引数の式が無ければ未解決で呼出しの文脈が不明か同じ呼出しを展開中の再帰か捕捉した引数を束縛する文脈が無ければ特定できない呼出し先となる実引数の式から解決した呼出し先</returns>
    private DelegateTargets CallableOf(
        IParameterSymbol parameter,
        DelegateCall call,
        CallBinding binding
    )
    {
        if (binding.Frame is not { } frame || binding.Site.Contains(call.Site.Operation))
            return IndeterminateTargets();

        if (frame.ArgumentFor(parameter) is not { } argument)
            return UnresolvedTargets();

        var targets = _delegates.Resolve(argument.Value, frame.Caller);
        if (targets.Unbound.Any(unbound => IsMissingBinding(unbound, frame)))
            targets.MarkIndeterminate();

        return targets;
    }

    /// <summary>呼出し文脈の連鎖に束縛が見つからなかった引数が表現の欠落による判定</summary>
    /// <param name="parameter">連鎖に束縛が見つからなかった引数</param>
    /// <param name="frame">引数の式を解決した呼出し文脈</param>
    /// <returns>引数を宣言した本体が連鎖の根の呼出しを含まず型の状態として捕捉された primary constructor の引数でもなければ束縛の欠落として true</returns>
    private bool IsMissingBinding(IParameterSymbol parameter, DelegateFrame frame) =>
        !DeadlineOperationFacts.IsPrimaryParameter(parameter)
        && parameter.ContainingSymbol is IMethodSymbol declaring
        && Model.TryGetUnit(declaring, out var declaringUnit)
        && DelegateFrame.Outermost(frame) is { } root
        && !declaringUnit.Contains(root.Call);

    /// <summary>式が分からない delegate 値の呼出し先</summary>
    /// <returns>解決できない値を含む呼出し先の集合</returns>
    private static DelegateTargets UnresolvedTargets()
    {
        var targets = new DelegateTargets();
        targets.MarkUnresolved();
        return targets;
    }

    /// <summary>source にあり表現の限界で特定できない delegate 値の呼出し先</summary>
    /// <returns>特定できない値を含む呼出し先の集合</returns>
    private static DelegateTargets IndeterminateTargets()
    {
        var targets = new DelegateTargets();
        targets.MarkIndeterminate();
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
