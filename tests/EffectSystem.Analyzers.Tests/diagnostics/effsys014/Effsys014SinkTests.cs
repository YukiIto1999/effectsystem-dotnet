using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>Deadline から導いた遅延を受ける実 BCL の timeout 生成面</summary>
public sealed class Effsys014SinkTests
{
    /// <summary>規範が挙げる timeout 生成の全ての形に対する診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_rejects_every_normative_timeout_sink_fed_by_remaining()
    {
        var diagnostics = await RunConsumer(
            """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using EffectSystem.Domain;

            namespace Shop.Infrastructure;

            internal static class Gateway
            {
                internal static async Task Call(Deadline deadline, TimeProvider clock, Task pending, CancellationToken token)
                {
                    using var constructed = new CancellationTokenSource(deadline.Remaining(clock));
                    using var withProvider = new CancellationTokenSource(deadline.Remaining(clock), clock);
                    using var milliseconds = new CancellationTokenSource((int)deadline.Remaining(clock).TotalMilliseconds);
                    using var scheduled = new CancellationTokenSource();
                    scheduled.CancelAfter(deadline.Remaining(clock));
                    scheduled.CancelAfter((int)deadline.Remaining(clock).TotalMilliseconds);
                    await pending.WaitAsync(deadline.Remaining(clock), token);
                    await pending.WaitAsync(deadline.Remaining(clock), clock, token);
                    await Task.Delay(deadline.Remaining(clock), token);
                    await Task.Delay((int)deadline.Remaining(clock).TotalMilliseconds, token);
                    await Task.Delay(deadline.Remaining(clock), clock, token);
                    using var timer = clock.CreateTimer(static _ => { }, null, deadline.Remaining(clock), Timeout.InfiniteTimeSpan);
                }
            }
            """
        );

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock))",
            "new CancellationTokenSource(deadline.Remaining(clock), clock)",
            "new CancellationTokenSource((int)deadline.Remaining(clock).TotalMilliseconds)",
            "scheduled.CancelAfter(deadline.Remaining(clock))",
            "scheduled.CancelAfter((int)deadline.Remaining(clock).TotalMilliseconds)",
            "pending.WaitAsync(deadline.Remaining(clock), token)",
            "pending.WaitAsync(deadline.Remaining(clock), clock, token)",
            "Task.Delay(deadline.Remaining(clock), token)",
            "Task.Delay((int)deadline.Remaining(clock).TotalMilliseconds, token)",
            "Task.Delay(deadline.Remaining(clock), clock, token)",
            "clock.CreateTimer(static _ => { }, null, deadline.Remaining(clock), Timeout.InfiniteTimeSpan)"
        );
    }

    /// <summary>同等の具象 timer と timed wait に対する診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_rejects_equivalent_timer_and_timed_wait_surfaces()
    {
        var diagnostics = await RunConsumer(
            """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using EffectSystem.Domain;

            namespace Shop.Infrastructure;

            internal static class Waiters
            {
                internal static async Task Call(
                    Deadline deadline, TimeProvider clock, Task<int> value, Task[] tasks, ITimer timer,
                    SemaphoreSlim gate, WaitHandle handle, CancellationToken token)
                {
                    _ = await value.WaitAsync(deadline.Remaining(clock), token);
                    timer.Change(deadline.Remaining(clock), Timeout.InfiniteTimeSpan);
                    using var raw = new Timer(static _ => { }, null, deadline.Remaining(clock), Timeout.InfiniteTimeSpan);
                    raw.Change(deadline.Remaining(clock), Timeout.InfiniteTimeSpan);
                    using var periodic = new PeriodicTimer(deadline.Remaining(clock));
                    value.Wait(deadline.Remaining(clock));
                    Task.WaitAll(tasks, deadline.Remaining(clock));
                    Task.WaitAny(tasks, deadline.Remaining(clock));
                    await gate.WaitAsync(deadline.Remaining(clock), token);
                    gate.Wait(deadline.Remaining(clock));
                    handle.WaitOne(deadline.Remaining(clock));
                    Thread.Sleep(deadline.Remaining(clock));
                }
            }
            """
        );

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "value.WaitAsync(deadline.Remaining(clock), token)",
            "timer.Change(deadline.Remaining(clock), Timeout.InfiniteTimeSpan)",
            "new Timer(static _ => { }, null, deadline.Remaining(clock), Timeout.InfiniteTimeSpan)",
            "raw.Change(deadline.Remaining(clock), Timeout.InfiniteTimeSpan)",
            "new PeriodicTimer(deadline.Remaining(clock))",
            "value.Wait(deadline.Remaining(clock))",
            "Task.WaitAll(tasks, deadline.Remaining(clock))",
            "Task.WaitAny(tasks, deadline.Remaining(clock))",
            "gate.WaitAsync(deadline.Remaining(clock), token)",
            "gate.Wait(deadline.Remaining(clock))",
            "handle.WaitOne(deadline.Remaining(clock))",
            "Thread.Sleep(deadline.Remaining(clock))"
        );
    }
}
