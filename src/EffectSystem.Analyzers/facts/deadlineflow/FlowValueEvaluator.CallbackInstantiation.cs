using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>呼出し箇所の文脈を保つ callback の実引数と結果の束縛</summary>
internal sealed partial class FlowValueEvaluator
{
    /// <summary>呼出し先自身の delegate 引数の呼出しを渡された実引数の delegate で置き換えた値</summary>
    /// <param name="binding">呼出し先自身の引数を実引数へ束縛する文脈</param>
    /// <param name="value">呼出しの記録を含む呼出し先の引数への依存を含む値</param>
    /// <returns>値に含まれる呼出しの箇所ごとの結果を合わせた値</returns>
    private FlowValue ResolveCalls(CallBinding binding, FlowValue value)
    {
        var results = InvokeSites(binding, value.Calls);
        return value.Invoked.Items.Aggregate(
            FlowValue.None,
            (joined, site) => JoinResult(joined, results, site)
        );
    }

    /// <summary>呼出しの箇所ごとの呼出し結果の不動点</summary>
    /// <param name="binding">呼出し先自身の引数を実引数へ束縛する文脈</param>
    /// <param name="calls">呼出しの記録</param>
    /// <returns>呼出しの箇所から実引数の delegate を呼んだ結果への対応</returns>
    private Dictionary<CallSite, FlowValue> InvokeSites(CallBinding binding, CallSet calls)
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
                changed |= Refresh(binding, call.Key, call.Value, results);
        } while (changed);

        return results;
    }

    /// <summary>呼出しの箇所の呼出し結果の更新</summary>
    /// <param name="binding">呼出し先自身の引数を実引数へ束縛する文脈</param>
    /// <param name="site">呼出しの箇所</param>
    /// <param name="record">箇所の呼出しの記録</param>
    /// <param name="results">呼出しの箇所ごとの現在の呼出し結果</param>
    /// <returns>結果が変わった場合に true</returns>
    private bool Refresh(
        CallBinding binding,
        CallSite site,
        CallRecord record,
        Dictionary<CallSite, FlowValue> results
    )
    {
        var flows = BoundArguments(binding, results, record.Arguments);
        var next = InvokeRecord(binding, site.Through(binding.Site), record, flows);
        if (next.Equals(results[site]))
            return false;

        results[site] = next;
        return true;
    }

    /// <summary>呼出しの箇所が呼出す全ての delegate 引数の呼出し結果の由来</summary>
    /// <param name="binding">呼出し先自身の引数を実引数へ束縛する文脈</param>
    /// <param name="site">要約を適用した後の呼出しの箇所</param>
    /// <param name="record">箇所の呼出しの記録</param>
    /// <param name="flows">呼出しの位置順の実引数の由来</param>
    /// <returns>呼出し先自身の引数は実引数の delegate への呼出し結果で外側の引数は呼出しの記録のままとした値</returns>
    private FlowValue InvokeRecord(
        CallBinding binding,
        CallSite site,
        CallRecord record,
        ImmutableArray<FlowValue> flows
    )
    {
        var call = CallOf(binding, site, record, flows);
        var resolved = record
            .Callees.Items.Where(binding.Own.Contains)
            .Aggregate(
                FlowValue.None,
                (value, parameter) =>
                    ActualFor(binding.Actuals, parameter) is { } callback
                        ? value.Join(InvokeActual(call, callback, binding))
                        : value
            );
        var outer = record.Callees.Except(binding.Own);
        if (outer.Count > 0)
            resolved = resolved.Join(FlowValue.OfInvokedCall(site, outer, flows, call.Origin));

        return record.Opaque ? resolved.Join(FlowValue.OfOpaqueCall(site, flows)) : resolved;
    }

    /// <summary>呼出しの記録を実引数の由来と束縛した実引数の式を持つ呼出しへ変換</summary>
    /// <param name="binding">呼出し先自身の引数を実引数へ束縛する文脈</param>
    /// <param name="site">要約を適用した後の呼出しの箇所</param>
    /// <param name="record">箇所の呼出しの記録</param>
    /// <param name="flows">呼出しの位置順の実引数の由来</param>
    /// <returns>由来を束縛する呼出しの文脈へ繋いだ呼出しで由来を特定できなければ実引数の式を特定できない呼出し</returns>
    private DelegateCall CallOf(
        CallBinding binding,
        CallSite site,
        CallRecord record,
        ImmutableArray<FlowValue> flows
    ) => new(site, flows, record.Origin is { } origin ? Rebased(binding, site, origin) : null);

    /// <summary>呼出しの由来の未束縛の文脈を由来の本体を実行する呼出し文脈へ繋いだ由来の作成</summary>
    /// <param name="binding">呼出し先自身の引数を実引数へ束縛する文脈</param>
    /// <param name="site">要約を適用した後の呼出しの箇所</param>
    /// <param name="origin">呼出しの記録の由来</param>
    /// <returns>由来の本体を含む呼出し文脈を呼出し先の lexical の連鎖の内側から探して繋いだ由来で見つからなければ同じ由来で呼出し先の本体なのに文脈が無いか同じ呼出しの再帰になる場合は特定できない由来</returns>
    private CallOrigin? Rebased(CallBinding binding, CallSite site, CallOrigin origin)
    {
        if (binding.Unit is not { } bindingUnit)
            return origin;

        var owner = origin.OwnerOperation(site.Operation);
        if (binding.Frame is null)
            return bindingUnit.Contains(owner) ? null : origin;

        for (var scope = binding.Frame; scope is not null; scope = scope.Lexical)
        {
            if (Model.TryGetUnit(scope.Method, out var scoped) && scoped.Contains(owner))
                return Anchored(origin, scope);
        }

        return origin;
    }

    /// <summary>由来の未束縛の文脈を呼出し文脈へ繋いだ由来の作成</summary>
    /// <param name="origin">呼出しの記録の由来</param>
    /// <param name="scope">由来の本体を呼び出した呼出し文脈</param>
    /// <returns>同じ呼出しを一つの経路に二度含まなければ文脈を繋いだ由来で含めば特定できない由来</returns>
    private static CallOrigin? Anchored(CallOrigin origin, DelegateFrame scope)
    {
        var rooted = DelegateFrame.Rooted(origin.Context, scope);
        return DelegateFrame.IsAcyclic(rooted) ? origin with { Context = rooted } : null;
    }

    /// <summary>呼出しの記録の実引数の由来を呼出しの実引数と呼出し結果で置き換えた配列</summary>
    /// <param name="binding">呼出し先自身の引数を実引数へ束縛する文脈</param>
    /// <param name="results">呼出しの箇所ごとの現在の呼出し結果</param>
    /// <param name="arguments">呼出し先の位置順の実引数の由来</param>
    /// <returns>呼出し元の引数と呼出し結果だけで表した位置順の実引数の由来</returns>
    private ImmutableArray<FlowValue> BoundArguments(
        CallBinding binding,
        Dictionary<CallSite, FlowValue> results,
        ImmutableArray<FlowValue> arguments
    ) =>
        [
            .. arguments.Select(argument =>
                argument.Invoked.Items.Aggregate(
                    Substitute(binding, argument),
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
