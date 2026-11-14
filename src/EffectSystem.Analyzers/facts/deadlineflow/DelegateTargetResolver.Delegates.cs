using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>source にある delegate の呼出しが返す delegate 値の解決</summary>
internal sealed partial class DelegateTargetResolver
{
    /// <summary>delegate の呼出しが返す delegate 値の収集</summary>
    /// <param name="invocation">戻り値が delegate である delegate の呼出し</param>
    /// <param name="frame">呼出しを含む本体の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void CollectDelegateReturns(
        IInvocationOperation invocation,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        var arguments = CallArgument.From(invocation.Arguments);
        if (!visits.EnterCall(invocation))
        {
            targets.MarkUnresolved();
            targets.Capture(arguments, frame);
            return;
        }

        try
        {
            var callees = new DelegateTargets();
            Collect(invocation.Instance, frame, callees, visits.Fork());
            var opaque = callees.Unresolved;
            foreach (var callee in callees.Targets)
            {
                if (TryGetFactory(callee.Method, out var unit))
                {
                    CollectReturns(
                        unit,
                        invocation,
                        callee.Method,
                        arguments,
                        frame,
                        callee.Frame,
                        targets,
                        visits
                    );
                }
                else
                {
                    opaque = true;
                }
            }

            targets.Captured.AddRange(callees.Captured);
            if (!opaque)
                return;

            targets.MarkUnresolved();
            targets.Capture(arguments, frame);
        }
        finally
        {
            visits.ExitCall(invocation);
        }
    }
}
