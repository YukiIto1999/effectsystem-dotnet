using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>呼出しが起動し得る timeout 生成面と source の本体の流れの検索</summary>
/// <param name="model">要約と delegate の定義値を保持する model</param>
internal sealed class CalleeCatalog(DeadlineFlowModel model)
{
    /// <summary>delegate の呼出し先の解決器</summary>
    private readonly DelegateTargetResolver _delegates = new(model, followCallSites: true);

    /// <summary>呼出しが起動し得る流れを持つ呼出し先の列挙</summary>
    /// <param name="call">呼出しか構築の operation</param>
    /// <param name="target">呼び出す method か constructor</param>
    /// <returns>framework の timeout 生成面と source で追跡できる呼出し先の流れ</returns>
    internal IEnumerable<CalleeFlow> Callees(IOperation call, IMethodSymbol target)
    {
        if (target.MethodKind != MethodKind.DelegateInvoke)
            return new[] { FlowOf(target, null) }.OfType<CalleeFlow>();

        var instance = (call as IInvocationOperation)?.Instance;
        return _delegates
            .Resolve(instance)
            .Targets.Select(delegateTarget => FlowOf(delegateTarget.Method, delegateTarget.Frame))
            .OfType<CalleeFlow>();
    }

    /// <summary>method の呼出しが持つ遅延か置換の流れ</summary>
    /// <param name="method">呼び出す method か constructor</param>
    /// <param name="frame">呼出し先を返した factory の呼出し文脈で直接の呼出しなら null</param>
    /// <returns>どちらでもなければ <c>null</c> となる framework の timeout 生成面か source の本体の流れ</returns>
    private CalleeFlow? FlowOf(IMethodSymbol method, DelegateFrame? frame)
    {
        var sinks = TimeoutSinkCatalog.DurationParameters(method);
        if (sinks.Count > 0)
            return new CalleeFlow(method, UnitSummary.ForTimeoutSink(sinks), frame);

        return model.TryGetUnit(method, out var callee)
            ? new CalleeFlow(method, model.SummaryOf(callee.Symbol), frame)
            : null;
    }
}
