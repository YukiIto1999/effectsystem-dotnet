using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>合体代入の式そのものが持つ値の遅延の由来</summary>
public sealed class Effsys014CoalescingResultTests
{
    /// <summary>合体代入の結果を変数へ保存する入口群と直接 timeout へ渡す入口群と helper の戻り値にする入口群と、由来が独立した対照群</summary>
    private const string ResultSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static async Task Assigned(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                TimeSpan? pending = null;
                TimeSpan? copy = pending ??= deadline.Remaining(clock);
                await Task.Delay(copy ?? TimeSpan.Zero, token);
            }

            internal static async Task Retained(Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                TimeSpan? pending = deadline.Remaining(clock);
                TimeSpan? copy = pending ??= own;
                await Task.Delay(copy ?? TimeSpan.Zero, token);
            }

            internal static async Task Direct(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                TimeSpan? pending = null;
                await Task.Delay(pending ??= deadline.Remaining(clock), token);
            }

            internal static async Task Returned(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                await Task.Delay(Resolve(deadline, clock), token);
            }

            internal static async Task IndependentCopy(Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                TimeSpan? pending = null;
                TimeSpan? copy = pending ??= own;
                await Task.Delay(copy ?? TimeSpan.Zero, token);
            }

            internal static async Task IndependentDirect(Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                TimeSpan? pending = null;
                await Task.Delay(pending ??= own, token);
            }

            internal static async Task IndependentReturned(Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                await Task.Delay(ResolveOwn(own), token);
            }

            private static TimeSpan Resolve(Deadline deadline, TimeProvider clock)
            {
                TimeSpan? pending = null;
                return pending ??= deadline.Remaining(clock);
            }

            private static TimeSpan ResolveOwn(TimeSpan own)
            {
                TimeSpan? pending = null;
                return pending ??= own;
            }
        }
        """;

    /// <summary>右辺を書き込む経路と代入先の値が残る経路のどちらの由来も式の値へ届く診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_the_value_of_a_coalescing_assignment_expression()
    {
        var diagnostics = await RunConsumer(ResultSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(copy ?? TimeSpan.Zero, token)",
            "Task.Delay(copy ?? TimeSpan.Zero, token)",
            "Task.Delay(pending ??= deadline.Remaining(clock), token)",
            "Task.Delay(Resolve(deadline, clock), token)"
        );
    }
}
