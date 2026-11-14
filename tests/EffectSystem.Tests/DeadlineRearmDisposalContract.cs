using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>Owner disposal ordering around active external timer operations</summary>
public sealed class DeadlineRearmDisposalContract
{
    /// <summary>Timer disposal after completion of an in-flight rearm operation</summary>
    /// <param name="blockClock">Clock observation instead of timer change barrier</param>
    /// <returns>Completion of owner lifecycle ordering assertions</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Disposal_awaits_inflight_rearm_before_disposing_the_timer(bool blockClock)
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(10));
        var rearmEntered = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        using var rearmRelease = new ManualResetEventSlim(false);
        var finish = new TaskCompletionSource<EffectExit<string, int>>();
        var disposalRelease = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var completed = new EffectExit<string, int>.Succeeded(7);
        var wakeup = Task.CompletedTask;
        Effect<NoRequirements, string, int> effect = new(
            (_, _, _) =>
            {
                var timer = clock.Timers.Single();
                timer.DisposeCompletion = disposalRelease.Task;
                var holdRearm = BlockRearm(rearmEntered, rearmRelease);
                if (blockClock)
                    clock.BeforeClockRead = holdRearm;
                else
                    timer.BeforeChange = holdRearm;
                wakeup = Task.Run(timer.FireEarly, CancellationToken.None);
                return new ValueTask<EffectExit<string, int>>(finish.Task);
            }
        );
        try
        {
            var run = new EffectRuntime<NoRequirements>(
                NoRequirements.Shared,
                clock,
                new RecordingDeadlineDiagnostics()
            )
                .Run(effect, deadline, _ => "expired", CancellationToken.None)
                .AsTask();
            await ExecutionBarrier.WaitFor(rearmEntered.Task, run);
            finish.SetResult(completed);
            var timer = clock.Timers.Single();
            var disposedDuringRearm = timer.DisposeStarted.Task.IsCompleted;
            var returnedDuringRearm = run.IsCompleted;
            rearmRelease.Set();
            await wakeup;
            await ExecutionBarrier.WaitFor(timer.DisposeStarted.Task, run);
            var returnedDuringDisposal = run.IsCompleted;
            disposalRelease.SetResult();
            var exit = await run;

            await Assert.That(disposedDuringRearm).IsFalse();
            await Assert.That(returnedDuringRearm || returnedDuringDisposal).IsFalse();
            await Assert.That(ReferenceEquals(exit, completed)).IsTrue();
            await Assert.That(timer.IsDisposed).IsTrue();
        }
        finally
        {
            rearmRelease.Set();
            finish.TrySetResult(completed);
            disposalRelease.TrySetResult();
            await wakeup;
        }
    }

    /// <summary>Bounded synchronous rearm barrier</summary>
    /// <param name="entered">Signal for entry into the blocked operation</param>
    /// <param name="release">Explicit permission to finish the operation</param>
    /// <returns>Callback blocking only after publishing its entry</returns>
    private static Action BlockRearm(TaskCompletionSource entered, ManualResetEventSlim release) =>
        () =>
        {
            entered.TrySetResult();
            if (!release.Wait(TimeSpan.FromSeconds(30)))
                throw new TimeoutException();
        };
}
