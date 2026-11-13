using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>source の helper を合成しても失わない callback の実引数</summary>
public sealed class Effsys014HigherOrderCompositionTests
{
    /// <summary>複数の helper を経て呼ぶ高階 callback の期限由来の追跡</summary>
    /// <returns>合成した呼出しの結果を使う timeout の診断の確認完了</returns>
    [Test]
    public async Task Effsys014_tracks_callback_arguments_through_composed_helpers()
    {
        var diagnostics = await RunConsumer(
            """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using EffectSystem.Domain;
            using Mapper = System.Func<System.Func<System.TimeSpan, System.TimeSpan>, System.TimeSpan, System.TimeSpan>;
            namespace Probe.Infrastructure;
            internal static class Host
            {
                internal static TimeSpan Apply(Mapper apply, Func<TimeSpan, TimeSpan> map, TimeSpan value) => apply(map, value);
                internal static TimeSpan Bridge(Mapper apply, Func<TimeSpan, TimeSpan> map, TimeSpan value) => Apply(apply, map, value);
                internal static TimeSpan Relay(Mapper apply, Func<TimeSpan, TimeSpan> map, TimeSpan value) => Bridge(apply, map, value);
                internal static Task Timed(Deadline deadline, TimeProvider clock, CancellationToken token)
                {
                    Mapper apply = (map, value) => map(value);
                    return Task.Delay(Relay(apply, value => value, deadline.Remaining(clock)), token);
                }
            }
            """
        );
        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(Relay(apply, value => value, deadline.Remaining(clock)), token)"
        );
    }

    /// <summary>helper が内部で作る callback の実体と実引数の追跡</summary>
    /// <returns>helper が作る恒等 callback を通る timeout の診断の確認完了</returns>
    [Test]
    public async Task Effsys014_tracks_a_callback_expression_introduced_inside_a_helper()
    {
        var diagnostics = await RunConsumer(
            """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using EffectSystem.Domain;
            using Mapper = System.Func<System.Func<System.TimeSpan, System.TimeSpan>, System.TimeSpan, System.TimeSpan>;
            namespace Probe.Infrastructure;
            internal static class Host
            {
                internal static TimeSpan Apply(Mapper apply, TimeSpan value) => apply(item => item, value);
                internal static Task Timed(Deadline deadline, TimeProvider clock, CancellationToken token)
                {
                    Mapper apply = (map, value) => map(value);
                    return Task.Delay(Apply(apply, deadline.Remaining(clock)), token);
                }
            }
            """
        );
        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(Apply(apply, deadline.Remaining(clock)), token)"
        );
    }

    /// <summary>factory が返す callback と捕捉した結果の呼出しごとの期限由来の追跡</summary>
    /// <param name="factoryBody">callback と結果を捕捉する factory の本体</param>
    /// <returns>入力を保つ callback の timeout だけの診断の確認完了</returns>
    [Test]
    [Arguments("return () => apply(map, value);")]
    [Arguments("var result = apply(map, value); return () => result;")]
    [Arguments(
        "Func<Func<TimeSpan, TimeSpan>, TimeSpan, Func<TimeSpan>> bind = (selected, input) => () => apply(selected, input); return bind(map, value);"
    )]
    public async Task Effsys014_preserves_factory_callback_environments(string factoryBody)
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
                private static Func<TimeSpan> Wrapper(Mapper apply, Func<TimeSpan, TimeSpan> map, TimeSpan value) =>
                    Factory(apply, map, value);
                internal static Task Timed(Deadline deadline, TimeProvider clock, CancellationToken token)
                {
                    Mapper apply = (map, value) => map(value);
                    var kept = Wrapper(apply, value => value, deadline.Remaining(clock));
                    var dropped = Wrapper(apply, value => TimeSpan.Zero, deadline.Remaining(clock));
                    _ = Task.Delay(dropped(), token);
                    return Task.Delay(kept(), token);
                }
            }
            """
        );
        await AssertSites(diagnostics, "EFFSYS014", "Task.Delay(kept(), token)");
    }
}
