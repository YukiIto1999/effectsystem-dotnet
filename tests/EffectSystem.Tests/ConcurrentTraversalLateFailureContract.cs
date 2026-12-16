using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>並行の走査の、呼び出し側の取り消しが届いた後に失敗で終えた子による組の終了の契約</summary>
public sealed class ConcurrentTraversalLateFailureContract
{
    /// <summary>呼び出し側の取り消しの後に失敗した子だけがあり、取り消しで始めなかった子があれば、組は取り消しで終えること</summary>
    [Test]
    public async Task Failures_after_caller_cancellation_do_not_hide_a_child_the_cancellation_left_unstarted()
    {
        var probe = new ConcurrentTraversalProbe(3);
        using var caller = new CancellationTokenSource();
        var run = probe.Start(
            2,
            index =>
                probe.Gated(
                    index,
                    index,
                    whenCanceled: new EffectExit<string, int>.Failed($"late{index}")
                ),
            caller.Token
        );
        await ExecutionBarrier.WaitFor(probe.Arrivals[0].Task, run);
        await ExecutionBarrier.WaitFor(probe.Arrivals[1].Task, run);

        await caller.CancelAsync();
        var exit = await run;

        await Assert.That(exit is EffectExit<string, IReadOnlyList<int>>.Canceled).IsTrue();
        await Assert.That(probe.Started.Order().SequenceEqual([0, 1])).IsTrue();
    }

    /// <summary>呼び出し側の取り消しが届いても、どの子も中断せず失敗で終えたなら、組は最初の失敗で終えること</summary>
    [Test]
    public async Task Caller_cancellation_that_interrupted_no_child_keeps_the_first_failure()
    {
        var probe = new ConcurrentTraversalProbe(2);
        using var caller = new CancellationTokenSource();
        var run = probe.Start(
            2,
            index =>
                probe.Gated(index, index, whenCanceled: new EffectExit<string, int>.Failed("late")),
            caller.Token
        );
        await ExecutionBarrier.WaitFor(probe.Arrivals[0].Task, run);
        await ExecutionBarrier.WaitFor(probe.Arrivals[1].Task, run);

        await caller.CancelAsync();
        var exit = await run;

        await Assert
            .That(exit is EffectExit<string, IReadOnlyList<int>>.Failed { Failure: "late" })
            .IsTrue();
    }
}
