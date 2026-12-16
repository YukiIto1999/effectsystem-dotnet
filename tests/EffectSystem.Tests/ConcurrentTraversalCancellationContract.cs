using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>並行の走査の、呼び出し側の取り消し、期限の超過、帰属しない取り消し、取り消しの通知の失敗による組の終了の契約</summary>
public sealed class ConcurrentTraversalCancellationContract
{
    /// <summary>呼び出し側の取り消しは、全ての子の終了を待った後に取り消しとして境界へ届き、まだ始めていない子を始めないこと</summary>
    [Test]
    public async Task Caller_cancellation_reaches_the_boundary_as_cancellation_after_every_child_ends()
    {
        var probe = new ConcurrentTraversalProbe(3);
        using var caller = new CancellationTokenSource();
        var run = probe.Start(2, index => probe.Gated(index, index), caller.Token);
        await ExecutionBarrier.WaitFor(probe.Arrivals[0].Task, run);
        await ExecutionBarrier.WaitFor(probe.Arrivals[1].Task, run);

        await caller.CancelAsync();
        var exit = await run;

        await Assert.That(exit is EffectExit<string, IReadOnlyList<int>>.Canceled).IsTrue();
        await Assert.That(probe.Started.Order().SequenceEqual([0, 1])).IsTrue();
        await Assert.That(probe.Running).IsEqualTo(0);
    }

    /// <summary>呼び出し側の取り消しが子を中断させた後に失敗した子があっても、組は取り消しで終えること</summary>
    [Test]
    public async Task Caller_cancellation_that_interrupted_the_children_first_wins_over_a_later_failure()
    {
        var probe = new ConcurrentTraversalProbe(2);
        using var caller = new CancellationTokenSource();
        var run = probe.Start(
            2,
            index =>
                index == 0
                    ? probe.Gated(0, 0, whenCanceled: new EffectExit<string, int>.Failed("late"))
                    : probe.Gated(1, 1),
            caller.Token
        );
        await ExecutionBarrier.WaitFor(probe.Arrivals[0].Task, run);
        await ExecutionBarrier.WaitFor(probe.Arrivals[1].Task, run);

        await caller.CancelAsync();
        var exit = await run;

        await Assert.That(exit is EffectExit<string, IReadOnlyList<int>>.Canceled).IsTrue();
    }

    /// <summary>最初の失敗が兄弟を中断させた後に届いた呼び出し側の取り消しは、組の終了を最初の失敗から変えないこと</summary>
    [Test]
    public async Task Caller_cancellation_after_the_first_failure_stopped_the_siblings_keeps_the_failure()
    {
        var probe = new ConcurrentTraversalProbe(2);
        var cleanup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var caller = new CancellationTokenSource();
        var run = probe.Start(
            2,
            index =>
                index == 0
                    ? probe.EndsAfter(0, 1, new EffectExit<string, int>.Failed("first"))
                    : probe.Gated(1, 1, cleanup.Task),
            caller.Token
        );
        await ExecutionBarrier.WaitFor(probe.Cancellations[1].Task, run);

        await caller.CancelAsync();
        cleanup.SetResult();
        var exit = await run;

        await Assert
            .That(exit is EffectExit<string, IReadOnlyList<int>>.Failed { Failure: "first" })
            .IsTrue();
    }

    /// <summary>兄弟の停止だけで始めなかった子は、後から届いた呼び出し側の取り消しで中断した子に数えないこと</summary>
    [Test]
    public async Task A_child_left_unstarted_by_the_first_failure_is_not_counted_as_interrupted()
    {
        var probe = new ConcurrentTraversalProbe(3);
        var cleanup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var caller = new CancellationTokenSource();
        var run = probe.Start(
            2,
            index =>
                index switch
                {
                    0 => probe.EndsAfter(0, 1, new EffectExit<string, int>.Failed("first")),
                    1 => probe.Gated(
                        1,
                        1,
                        cleanup.Task,
                        whenCanceled: new EffectExit<string, int>.Failed("second")
                    ),
                    _ => probe.Gated(2, 2),
                },
            caller.Token
        );
        await ExecutionBarrier.WaitFor(probe.Cancellations[1].Task, run);

        await caller.CancelAsync();
        cleanup.SetResult();
        var exit = await run;

        await Assert
            .That(exit is EffectExit<string, IReadOnlyList<int>>.Failed { Failure: "first" })
            .IsTrue();
        await Assert.That(probe.Started.Order().SequenceEqual([0, 1])).IsTrue();
    }

    /// <summary>期限の超過は、子を取り消しで終えさせ、期限を設けた境界でだけ想定内の失敗になること</summary>
    [Test]
    public async Task An_expired_deadline_cancels_the_children_and_becomes_the_boundary_failure()
    {
        var clock = new ManualTimeProvider();
        var probe = new ConcurrentTraversalProbe(2);
        var run = new EffectRuntime<NoRequirements>(
            NoRequirements.Shared,
            clock,
            new RecordingDeadlineDiagnostics()
        )
            .Run(
                new EffectContext<NoRequirements, string>().TraverseConcurrent(
                    Enumerable.Range(0, 2),
                    2,
                    index => probe.Gated(index, index)
                ),
                Deadline.FromBudget(clock, TimeSpan.FromSeconds(1)),
                _ => "expired",
                CancellationToken.None
            )
            .AsTask();
        await ExecutionBarrier.WaitFor(probe.Arrivals[0].Task, run);
        await ExecutionBarrier.WaitFor(probe.Arrivals[1].Task, run);

        clock.Advance(TimeSpan.FromSeconds(1));
        var exit = await run;

        await Assert
            .That(exit is EffectExit<string, IReadOnlyList<int>>.Failed { Failure: "expired" })
            .IsTrue();
        await Assert.That(probe.Cancellations[0].Task.IsCompleted).IsTrue();
        await Assert.That(probe.Cancellations[1].Task.IsCompleted).IsTrue();
    }

    /// <summary>誰も要求していない子の取り消しは、送出した例外を保ったまま、帰属しない中断として境界へ届くこと</summary>
    [Test]
    public async Task An_unrequested_cancellation_of_a_child_reaches_the_boundary_with_its_exception()
    {
        var probe = new ConcurrentTraversalProbe(2);
        var unrequested = new OperationCanceledException("dependency timeout");
        var run = probe.Start(
            2,
            index => index == 0 ? probe.Gated(0, 0) : probe.ThrowsAfter(1, 0, unrequested)
        );

        var exit = await run;

        await Assert
            .That(
                exit
                    is EffectExit<string, IReadOnlyList<int>>.Defected
                    {
                        Exception: UnattributedCancellationException { InnerException: var inner },
                    }
                    && ReferenceEquals(inner, unrequested)
            )
            .IsTrue();
        await Assert.That(probe.Cancellations[0].Task.IsCompleted).IsTrue();
    }

    /// <summary>子へ伝えた取り消しの callback が失敗すると、走査の終了を保った解放の欠陥になること</summary>
    [Test]
    public async Task A_failing_cancellation_callback_keeps_the_traversal_exit_in_the_release_exception()
    {
        var probe = new ConcurrentTraversalProbe(2);
        var callback = new InvalidOperationException("callback");
        var run = probe.Start(
            2,
            index =>
                index == 0
                    ? probe.Gated(0, 0, callbackFailure: callback)
                    : probe.EndsAfter(1, 0, new EffectExit<string, int>.Failed("wrong"))
        );

        var exit = await run;

        await Assert
            .That(
                exit
                    is EffectExit<string, IReadOnlyList<int>>.Defected
                    {
                        Exception: ResourceReleaseException<string, IReadOnlyList<int>>
                        {
                            UseOutcome: ResourceUseOutcome<string, IReadOnlyList<int>>.Returned
                            {
                                Exit: EffectExit<string, IReadOnlyList<int>>.Failed
                                {
                                    Failure: "wrong",
                                },
                            },
                        },
                    }
            )
            .IsTrue();
        var notification = ((EffectExit<string, IReadOnlyList<int>>.Defected)exit)
            .Exception
            .InnerException!;
        await Assert
            .That(
                DeadlineOwnerFaultAssertions
                    .Leaves(notification)
                    .Count(leaf => ReferenceEquals(leaf, callback))
            )
            .IsEqualTo(1);
    }
}
