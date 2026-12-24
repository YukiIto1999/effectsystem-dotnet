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

    /// <summary>Early wakeups after a wall clock jump rearmed against the monotonic remainder</summary>
    /// <param name="shiftSeconds">Wall clock correction relative to the origin before the wakeup</param>
    [Test]
    [Arguments(-3600L)]
    [Arguments(0L)]
    [Arguments(3600L)]
    public async Task Wall_clock_jumps_neither_advance_nor_delay_the_deadline(long shiftSeconds)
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
        clock.Advance(TimeSpan.FromSeconds(4));
        clock.SetUtcNow(ManualTimeProvider.Origin.AddSeconds(shiftSeconds));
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

        await Assert.That(rearmed).IsEqualTo(TimeSpan.FromSeconds(6));
        await Assert.That(canceledAtEarlyWake || canceledBeforeDeadline).IsFalse();
        await Assert.That(canceledAtDeadline).IsTrue();
        await Assert.That(exit is EffectExit<string, int>.Failed { Failure: "expired" }).IsTrue();
        await AssertSchedule(clock, timer);
    }

    /// <summary>Wall clock jump past the deadline without monotonic movement</summary>
    [Test]
    public async Task A_wall_clock_jump_past_the_deadline_does_not_expire_it()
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
        clock.SetUtcNow(ManualTimeProvider.Origin.AddDays(1));
        timer.FireEarly();
        var canceledAfterJump = token.IsCancellationRequested;
        var rearmed = timer.Schedules[^1].DueTime;
        finish.SetResult();
        var exit = await run;

        await Assert.That(canceledAfterJump).IsFalse();
        await Assert.That(rearmed).IsEqualTo(TimeSpan.FromSeconds(10));
        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 1 }).IsTrue();
        await AssertSchedule(clock, timer);
    }

    /// <summary>Largest budget without a native timer overflow near its end</summary>
    /// <remarks>The final remainder is not a multiple of the spacing of doubles near <see cref="long.MaxValue" />, so a floating point elapsed time conversion misplaces the final slice</remarks>
    [Test]
    public async Task The_maximum_budget_uses_bounded_timer_slices()
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(clock, TimeSpan.MaxValue);
        var entered = new TaskCompletionSource<CancellationToken>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var run = Start(clock, deadline, entered, finish);
        await ExecutionBarrier.WaitFor(entered.Task, run);
        var token = await entered.Task;
        var timer = clock.Timers.Single();
        var firstSlice = timer.Schedules[^1].DueTime;
        var finalRemainder = TimeSpan.FromTicks(123_456_789);
        clock.Elapse(TimeSpan.MaxValue - finalRemainder);
        timer.FireEarly();
        var canceledNearDeadline = token.IsCancellationRequested;
        var finalSlice = timer.Schedules[^1].DueTime;
        finish.SetResult();
        var exit = await run;

        await Assert.That(firstSlice).IsEqualTo(NativeSlice);
        await Assert.That(finalSlice).IsEqualTo(finalRemainder);
        await Assert.That(canceledNearDeadline).IsFalse();
        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 1 }).IsTrue();
        await AssertSchedule(clock, timer);
    }

    /// <summary>Execution held until the test finishes driving the clock</summary>
    /// <param name="clock">Controllable runtime clock</param>
    /// <param name="deadline">Original deadline</param>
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
