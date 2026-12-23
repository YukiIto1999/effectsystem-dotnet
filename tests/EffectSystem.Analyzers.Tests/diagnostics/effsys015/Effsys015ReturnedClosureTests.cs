using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>delegate の呼出しが返す closure の入れ子と分岐を経る Deadline の同一性</summary>
public sealed class Effsys015ReturnedClosureTests
{
    /// <summary>入れ子の lambda が捕捉した結果と同じ delegate の二つの呼出しが返す closure の呼出しごとの同一性の判定</summary>
    /// <param name="factoryBody">callback を捕捉する closure を delegate の呼出しで返す factory の本体</param>
    /// <returns>再構築する callback の結果だけの診断の確認完了</returns>
    [Test]
    [Arguments(
        "Func<Func<Deadline, Deadline>, Func<Deadline, Func<Deadline>>> curry = selected => input => () => apply(selected, input); return curry(map)(value);"
    )]
    [Arguments(
        "Func<Func<Deadline, Deadline>, Deadline, Func<Deadline>> bind = (selected, input) => () => apply(selected, input); Func<Deadline, Deadline> keep = current => current; return value.Budget > TimeSpan.MinValue ? bind(keep, value) : bind(map, value);"
    )]
    public async Task Effsys015_binds_closures_returned_by_nested_and_alternative_delegate_calls(
        string factoryBody
    )
    {
        var diagnostics = await RunConsumer(
            $$"""
            using System;
            using EffectSystem.Domain;
            using Mapper = System.Func<System.Func<EffectSystem.Domain.Deadline, EffectSystem.Domain.Deadline>, EffectSystem.Domain.Deadline, EffectSystem.Domain.Deadline>;
            namespace Probe.Infrastructure;
            internal static class Host
            {
                private static TimeSpan Next(Deadline deadline) => deadline.Budget;
                private static Func<Deadline> Factory(Mapper apply, Func<Deadline, Deadline> map, Deadline value)
                {
                    {{factoryBody}}
                }
                internal static TimeSpan Forward(Deadline deadline)
                {
                    Mapper apply = (map, value) => map(value);
                    var kept = Factory(apply, value => value, deadline);
                    var rebuilt = Factory(apply, value => new Deadline(), deadline);
                    _ = Next(kept());
                    return Next(rebuilt());
                }
            }
            """
        );
        await AssertSites(diagnostics, "EFFSYS015", "rebuilt()");
    }
}
