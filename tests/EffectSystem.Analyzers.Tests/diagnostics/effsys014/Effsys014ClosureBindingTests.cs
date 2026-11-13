using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>捕捉した callback を持つ一つの closure の呼出しごとと捕捉した書込みと再帰の期限由来の追跡</summary>
public sealed class Effsys014ClosureBindingTests
{
    /// <summary>同じ closure を異なる callback で二度呼ぶ hop と helper が捕捉した結果を別の lambda から読む hop と factory の再帰を経る hop</summary>
    private const string ClosureSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;
        using Mapper = System.Func<System.Func<System.TimeSpan, System.TimeSpan>, System.TimeSpan, System.TimeSpan>;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static async Task TwoSites(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Mapper apply = (map, value) => map(value);
                var run = Bind(apply);
                await Task.Delay(run(span => TimeSpan.FromSeconds(1), deadline.Remaining(clock)), token);
                await Task.Delay(run(span => span, deadline.Remaining(clock)), token);
            }

            internal static async Task Captured(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Mapper apply = (map, value) => map(value);
                await Task.Delay(Hold(apply, span => span, deadline.Remaining(clock)), token);
                await Task.Delay(Hold(apply, span => TimeSpan.FromSeconds(1), deadline.Remaining(clock)), token);
            }

            internal static Task Recursive(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Mapper apply = (map, value) => map(value);
                return Task.Delay(Spin(apply, span => span, deadline.Remaining(clock), 2)(), token);
            }

            private static Mapper Bind(Mapper apply) => (map, value) => apply(map, value);

            private static TimeSpan Hold(Mapper apply, Func<TimeSpan, TimeSpan> map, TimeSpan input)
            {
                var result = apply(map, input);
                Func<TimeSpan> read = () => result;
                return read();
            }

            private static Func<TimeSpan> Spin(Mapper apply, Func<TimeSpan, TimeSpan> map, TimeSpan value, int depth) =>
                depth == 0 ? () => apply(map, value) : Spin(apply, map, value, depth - 1);
        }
        """;

    /// <summary>closure の呼出しごとに渡した callback の結果だけが timeout へ届く判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_binds_the_callback_of_each_call_of_one_closure()
    {
        var diagnostics = await RunConsumer(ClosureSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(run(span => span, deadline.Remaining(clock)), token)",
            "Task.Delay(Hold(apply, span => span, deadline.Remaining(clock)), token)",
            "Task.Delay(Spin(apply, span => span, deadline.Remaining(clock), 2)(), token)"
        );
    }
}
