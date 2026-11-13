using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>Single timer rearming across native timer limits and clock changes</summary>
public sealed class DeadlineTimerContract
{
    /// <summary>Largest supported native timer slice</summary>
    private static readonly TimeSpan NativeSlice = TimeSpan.FromMilliseconds(uint.MaxValue - 1L);

    /// <summary>Long budgets without expiration at intermediate timer slices</summary>
    [Test]
    public async Task A_budget_above_the_native_limit_rearms_one_timer_without_expiring_early()
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(
            clock,
            NativeSlice + NativeSlice + TimeSpan.FromSeconds(17)
        );
        var entered = new TaskCompletionSource<CancellationToken>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var run = Start(clock, deadline, entered, finish);
        await ExecutionBarrier.WaitFor(entered.Task, run);
        var token = await entered.Task;
        var timer = clock.Timers.Single();
        var firstSlice = timer.Schedules[^1].DueTime;
        clock.Advance(NativeSlice);
        var canceledAfterFirstSlice = token.IsCancellationRequested;
        var secondSlice = timer.Schedules[^1].DueTime;
        clock.Advance(NativeSlice);
        var canceledAfterSecondSlice = token.IsCancellationRequested;
        var finalSlice = timer.Schedules[^1].DueTime;
        clock.Advance(TimeSpan.FromSeconds(16));
        var canceledBeforeDeadline = token.IsCancellationRequested;
        clock.Advance(TimeSpan.FromSeconds(1));
        await ExecutionBarrier.WaitForCancellation(run, token);
        var canceledAtDeadline = token.IsCancellationRequested;
        finish.SetResult();
        var exit = await run;

        await Assert.That(firstSlice).IsEqualTo(NativeSlice);
        await Assert.That(secondSlice).IsEqualTo(NativeSlice);
        await Assert.That(finalSlice).IsEqualTo(TimeSpan.FromSeconds(17));
        await Assert
            .That(canceledAfterFirstSlice || canceledAfterSecondSlice || canceledBeforeDeadline)
            .IsFalse();
        await Assert.That(canceledAtDeadline).IsTrue();
        await Assert.That(exit is EffectExit<string, int>.Failed { Failure: "expired" }).IsTrue();
        await AssertSchedule(clock, timer);
    }

    /// <summary>Early wakeups rearmed against the current absolute remainder</summary>
    /// <param name="moveBackward">Backward wall clock movement before the wakeup</param>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Early_or_backward_clock_wakeups_do_not_cancel_before_the_absolute_deadline(
        bool moveBackward
    )
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(10));
        var entered = new TaskCompletionSource<CancellationToken>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var run = Start(clock, deadline, entered, finish);
        await ExecutionBarrier.WaitFor(entered.Task, run);
        var token = await entered.Task;
        var timer = clock.Timers.Single();
        clock.SetUtcNow(ManualTimeProvider.Origin.AddSeconds(moveBackward ? -5 : 4));
        timer.FireEarly();
        var canceledAtEarlyWake = token.IsCancellationRequested;
        var rearmed = timer.Schedules[^1].DueTime;
        clock.Advance(rearmed - TimeSpan.FromTicks(1));
        var canceledBeforeDeadline = token.IsCancellationRequested;
        clock.Advance(TimeSpan.FromTicks(1));
        await ExecutionBarrier.WaitForCancellation(run, token);
        var canceledAtDeadline = token.IsCancellationRequested;
        finish.SetResult();
        var exit = await run;

        await Assert.That(rearmed).IsEqualTo(TimeSpan.FromSeconds(moveBackward ? 15 : 6));
        await Assert.That(canceledAtEarlyWake || canceledBeforeDeadline).IsFalse();
        await Assert.That(canceledAtDeadline).IsTrue();
        await Assert.That(exit is EffectExit<string, int>.Failed { Failure: "expired" }).IsTrue();
        await AssertSchedule(clock, timer);
    }

    /// <summary>Representable maximum deadline without a native timer overflow</summary>
    [Test]
    public async Task The_maximum_absolute_deadline_uses_bounded_timer_slices()
    {
        var clock = new ManualTimeProvider();
        var deadline = new Deadline(DateTimeOffset.MaxValue);
        var entered = new TaskCompletionSource<CancellationToken>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var run = Start(clock, deadline, entered, finish);
        await ExecutionBarrier.WaitFor(entered.Task, run);
        var token = await entered.Task;
        var timer = clock.Timers.Single();
        var firstSlice = timer.Schedules[^1].DueTime;
        clock.SetUtcNow(DateTimeOffset.MaxValue.AddSeconds(-1));
        timer.FireEarly();
        var canceledBeforeDeadline = token.IsCancellationRequested;
        var finalSlice = timer.Schedules[^1].DueTime;
        clock.Advance(TimeSpan.FromSeconds(1));
        await ExecutionBarrier.WaitForCancellation(run, token);
        finish.SetResult();
        var exit = await run;

        await Assert.That(firstSlice).IsEqualTo(NativeSlice);
        await Assert.That(finalSlice).IsEqualTo(TimeSpan.FromSeconds(1));
        await Assert.That(canceledBeforeDeadline).IsFalse();
        await Assert.That(exit is EffectExit<string, int>.Failed { Failure: "expired" }).IsTrue();
        await AssertSchedule(clock, timer);
    }

    /// <summary>Execution held until the test finishes driving the clock</summary>
    /// <param name="clock">Controllable runtime clock</param>
    /// <param name="deadline">Original absolute deadline</param>
    /// <param name="entered">Published runtime cancellation token</param>
    /// <param name="finish">Completion barrier independent of cancellation</param>
    /// <returns>Runtime completion classified after the barrier</returns>
    private static Task<EffectExit<string, int>> Start(
        ManualTimeProvider clock,
        Deadline deadline,
        TaskCompletionSource<CancellationToken> entered,
        TaskCompletionSource finish
    )
    {
        var effect = new EffectContext<NoRequirements, string>().Try(
            async (_, _, token) =>
            {
                entered.SetResult(token);
                await finish.Task.ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                return 1;
            },
            _ => throw new InvalidOperationException()
        );
        return new EffectRuntime<NoRequirements>(
            NoRequirements.Shared,
            clock,
            new RecordingDeadlineDiagnostics()
        )
            .Run(effect, deadline, _ => "expired", CancellationToken.None)
            .AsTask();
    }

    /// <summary>One disposed timer with bounded nonrecurring schedules</summary>
    /// <param name="clock">Clock recording runtime timer creation</param>
    /// <param name="timer">Originally created timer instance</param>
    /// <returns>Completion of schedule assertions</returns>
    private static async Task AssertSchedule(
        ManualTimeProvider clock,
        ManualTimeProvider.ManualTimer timer
    )
    {
        await Assert.That(clock.Timers.Count).IsEqualTo(1);
        await Assert.That(ReferenceEquals(clock.Timers[0], timer)).IsTrue();
        await Assert.That(timer.IsDisposed).IsTrue();
        await Assert
            .That(timer.Schedules.All(schedule => schedule.Period == Timeout.InfiniteTimeSpan))
            .IsTrue();
        await Assert
            .That(
                timer.Schedules.All(schedule =>
                    schedule.DueTime == Timeout.InfiniteTimeSpan
                    || (schedule.DueTime >= TimeSpan.Zero && schedule.DueTime <= NativeSlice)
                )
            )
            .IsTrue();
    }
}
