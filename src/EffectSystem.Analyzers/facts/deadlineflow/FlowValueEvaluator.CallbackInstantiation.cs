using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>呼出し箇所の文脈を保つ callback の実引数と結果の束縛</summary>
internal sealed partial class FlowValueEvaluator
{
    /// <summary>呼出し先自身の delegate 引数の呼出しを渡された実引数の delegate で置き換えた値</summary>
    /// <param name="own">呼出し先自身の引数</param>
    /// <param name="context">要約を適用する呼出しの文脈</param>
    /// <param name="actuals">呼出しの実引数</param>
    /// <param name="value">呼出しの記録を含む呼出し先の引数への依存を含む値</param>
    /// <returns>値に含まれる呼出しの箇所ごとの結果を合わせた値</returns>
    private FlowValue ResolveCalls(
        ParameterSet own,
        CallSite context,
        ImmutableArray<ActualArgument> actuals,
        FlowValue value
    )
    {
        var results = InvokeSites(own, context, actuals, value.Calls);
        return value.Invoked.Items.Aggregate(
            FlowValue.None,
            (joined, site) => JoinResult(joined, results, site)
        );
    }

    /// <summary>呼出しの箇所ごとの呼出し結果の不動点</summary>
    /// <param name="own">呼出し先自身の引数</param>
    /// <param name="context">要約を適用する呼出しの文脈</param>
    /// <param name="actuals">呼出しの実引数</param>
    /// <param name="calls">呼出しの記録</param>
    /// <returns>呼出しの箇所から実引数の delegate を呼んだ結果への対応</returns>
    private Dictionary<CallSite, FlowValue> InvokeSites(
        ParameterSet own,
        CallSite context,
        ImmutableArray<ActualArgument> actuals,
        CallSet calls
    )
    {
        var sites = calls.Items.ToList();
        var results = new Dictionary<CallSite, FlowValue>();
        foreach (var site in sites.Select(call => call.Key))
            results[site] = FlowValue.None;

        bool changed;
        do
        {
            changed = false;
            foreach (var call in sites)
                changed |= Refresh(call.Key, call.Value, own, context, actuals, results);
        } while (changed);

        return results;
    }

    /// <summary>呼出しの箇所の呼出し結果の更新</summary>
    /// <param name="site">呼出しの箇所</param>
    /// <param name="record">箇所の呼出しの記録</param>
    /// <param name="own">呼出し先自身の引数</param>
    /// <param name="context">要約を適用する呼出しの文脈</param>
    /// <param name="actuals">呼出しの実引数</param>
    /// <param name="results">呼出しの箇所ごとの現在の呼出し結果</param>
    /// <returns>結果が変わった場合に true</returns>
    private bool Refresh(
        CallSite site,
        CallRecord record,
        ParameterSet own,
        CallSite context,
        ImmutableArray<ActualArgument> actuals,
        Dictionary<CallSite, FlowValue> results
    )
    {
        var flows = BoundArguments(own, context, actuals, results, record.Arguments);
        var next = InvokeRecord(site.Through(context), record, own, actuals, flows);
        if (next.Equals(results[site]))
            return false;

        results[site] = next;
        return true;
    }

    /// <summary>呼出しの箇所が呼出す全ての delegate 引数の呼出し結果の由来</summary>
    /// <param name="site">要約を適用した後の呼出しの箇所</param>
    /// <param name="record">箇所の呼出しの記録</param>
    /// <param name="own">呼出し先自身の引数</param>
    /// <param name="actuals">呼出しの実引数</param>
    /// <param name="flows">呼出しの位置順の実引数の由来</param>
    /// <returns>呼出し先自身の引数は実引数の delegate への呼出し結果で外側の引数は呼出しの記録のままとした値</returns>
    private FlowValue InvokeRecord(
        CallSite site,
        CallRecord record,
        ParameterSet own,
        ImmutableArray<ActualArgument> actuals,
        ImmutableArray<FlowValue> flows
    )
    {
        var resolved = record
            .Callees.Items.Where(own.Contains)
            .Aggregate(
                FlowValue.None,
                (value, parameter) =>
                    ActualFor(actuals, parameter) is { } callback
                        ? value.Join(InvokeActual(site, callback, flows))
                        : value
            );
        var outer = record.Callees.Except(own);
        return outer.Count == 0
            ? resolved
            : resolved.Join(FlowValue.OfInvokedCall(site, outer, flows));
    }

    /// <summary>呼出しの記録の実引数の由来を呼出しの実引数と呼出し結果で置き換えた配列</summary>
    /// <param name="own">呼出し先自身の引数</param>
    /// <param name="context">要約を適用する呼出しの文脈</param>
    /// <param name="actuals">呼出しの実引数</param>
    /// <param name="results">呼出しの箇所ごとの現在の呼出し結果</param>
    /// <param name="arguments">呼出し先の位置順の実引数の由来</param>
    /// <returns>呼出し元の引数と呼出し結果だけで表した位置順の実引数の由来</returns>
    private ImmutableArray<FlowValue> BoundArguments(
        ParameterSet own,
        CallSite context,
        ImmutableArray<ActualArgument> actuals,
        Dictionary<CallSite, FlowValue> results,
        ImmutableArray<FlowValue> arguments
    ) =>
        [
            .. arguments.Select(argument =>
                argument.Invoked.Items.Aggregate(
                    Substitute(own, context, actuals, argument),
                    (joined, site) => JoinResult(joined, results, site)
                )
            ),
        ];

    /// <summary>呼出し結果の合流</summary>
    /// <param name="joined">合流先の値</param>
    /// <param name="results">呼出しの箇所ごとの現在の呼出し結果</param>
    /// <param name="site">結果を取り込む呼出しの箇所</param>
    /// <returns>箇所の結果が無ければ合流先のままとなる結果を取り込んだ値</returns>
    private static FlowValue JoinResult(
        FlowValue joined,
        Dictionary<CallSite, FlowValue> results,
        CallSite site
    ) => results.TryGetValue(site, out var result) ? joined.Join(result) : joined;
}
