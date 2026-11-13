using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>delegate の呼出しが返す closure の入れ子と分岐と未知の呼出し先を経る期限由来の遅延の追跡</summary>
public sealed class Effsys014ReturnedClosureTests
{
    /// <summary>入れ子の lambda が捕捉した結果と同じ delegate の二つの呼出しが返す closure の呼出しごとの期限由来の追跡</summary>
    /// <param name="factoryBody">callback を捕捉する closure を delegate の呼出しで返す factory の本体</param>
    /// <returns>入力を保つ callback の timeout だけの診断の確認完了</returns>
    [Test]
    [Arguments(
        "Func<Func<TimeSpan, TimeSpan>, Func<TimeSpan, Func<TimeSpan>>> curry = selected => input => () => apply(selected, input); return curry(map)(value);"
    )]
    [Arguments(
        "Func<Func<TimeSpan, TimeSpan>, TimeSpan, Func<TimeSpan>> bind = (selected, input) => () => apply(selected, input); Func<TimeSpan, TimeSpan> drop = _ => TimeSpan.Zero; return value > TimeSpan.MinValue ? bind(drop, value) : bind(map, value);"
    )]
    public async Task Effsys014_binds_closures_returned_by_nested_and_alternative_delegate_calls(
        string factoryBody
    )
    {
        var diagnostics = await RunConsumer(
            $$"""
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using EffectSystem.Domain;
            using Mapper = System.Func<System.Func<System.TimeSpan, System.TimeSpan>, System.TimeSpan, System.TimeSpan>;
            namespace Probe.Infrastructure;
            internal static class Host
            {
                private static Func<TimeSpan> Factory(Mapper apply, Func<TimeSpan, TimeSpan> map, TimeSpan value)
                {
                    {{factoryBody}}
                }
                internal static Task Timed(Deadline deadline, TimeProvider clock, CancellationToken token)
                {
                    Mapper apply = (map, value) => map(value);
                    var kept = Factory(apply, value => value, deadline.Remaining(clock));
                    var dropped = Factory(apply, value => TimeSpan.Zero, deadline.Remaining(clock));
                    _ = Task.Delay(dropped(), token);
                    return Task.Delay(kept(), token);
                }
            }
            """
        );
        await AssertSites(diagnostics, "EFFSYS014", "Task.Delay(kept(), token)");
    }

    /// <summary>呼出し先を特定できない delegate の呼出しが返す closure が捕捉し得る実引数の保持</summary>
    /// <returns>期限由来の実引数を渡した呼出しだけの診断の確認完了</returns>
    [Test]
    public async Task Effsys014_keeps_the_arguments_an_unknown_delegate_call_may_capture()
    {
        var diagnostics = await RunConsumer(
            """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using EffectSystem.Domain;
            namespace Probe.Infrastructure;
            internal static class Host
            {
                private static Func<TimeSpan> Open(Func<TimeSpan, Func<TimeSpan>> make, TimeSpan value) => make(value);
                internal static Task Direct(Deadline deadline, TimeProvider clock, Func<TimeSpan, Func<TimeSpan>> make, CancellationToken token) =>
                    Task.Delay(make(deadline.Remaining(clock))(), token);
                internal static Task ViaFactory(Deadline deadline, TimeProvider clock, Func<TimeSpan, Func<TimeSpan>> make, CancellationToken token) =>
                    Task.Delay(Open(make, deadline.Remaining(clock))(), token);
                internal static Task Independent(Func<TimeSpan, Func<TimeSpan>> make, CancellationToken token) =>
                    Task.Delay(make(TimeSpan.FromSeconds(1))(), token);
            }
            """
        );
        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(make(deadline.Remaining(clock))(), token)",
            "Task.Delay(Open(make, deadline.Remaining(clock))(), token)"
        );
    }
}
