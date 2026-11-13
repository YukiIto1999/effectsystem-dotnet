using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>Owned asynchronous cancellation notification completion</summary>
public sealed class DeadlineNotificationContract
{
    /// <summary>Callback faults retained after cooperative deadline cancellation</summary>
    /// <param name="throwCallback">Original exception from the consumer callback</param>
    /// <returns>Completion of notification ownership assertions</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Runtime_awaits_real_callback_completion_before_returning(bool throwCallback)
    {
        var clock = new ManualTimeProvider();
        var failure = new InvalidOperationException("notification");
        using var notification = new DeadlineNotificationBarrier(throwCallback ? failure : null);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource();
        Effect<NoRequirements, string, int> effect = new(
            async (_, _, token) =>
            {
                notification.Register(token);
                entered.SetResult();
                await finish.Task.ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                return new EffectExit<string, int>.Succeeded(7);
            }
        );
        var mapped = 0;
        var run = new EffectRuntime<NoRequirements>(
            NoRequirements.Shared,
            clock,
            new RecordingDeadlineDiagnostics()
        )
            .Run(
                effect,
                Deadline.FromBudget(clock, TimeSpan.FromSeconds(1)),
                _ =>
                {
                    mapped++;
                    return "expired";
                },
                CancellationToken.None
            )
            .AsTask();
        await ExecutionBarrier.WaitFor(entered.Task, run);
        clock.Advance(TimeSpan.FromSeconds(1));
        await ExecutionBarrier.WaitFor(notification.Entered.Task, run);
        finish.SetResult();
        await ExecutionBarrier.WaitFor(clock.Timers.Single().DisposeStarted.Task, run);
        var returnedBeforeNotification = run.IsCompleted;
        notification.Release.Set();
        var exit = await run;

        await Assert.That(returnedBeforeNotification).IsFalse();
        await Assert.That(notification.Calls).IsEqualTo(1);
        await Assert.That(mapped).IsEqualTo(1);
        await Assert.That(clock.Timers.Single().IsDisposed).IsTrue();
        if (!throwCallback)
        {
            await Assert
                .That(exit is EffectExit<string, int>.Failed { Failure: "expired" })
                .IsTrue();
            return;
        }
        await AssertNotificationFault(exit, failure);
    }

    /// <summary>Deadline failure retained alongside the original callback exception</summary>
    /// <param name="exit">Observed runtime exit</param>
    /// <param name="failure">Original callback exception</param>
    /// <returns>Completion of retained outcome and exception identity assertions</returns>
    private static async Task AssertNotificationFault(
        EffectExit<string, int> exit,
        Exception failure
    )
    {
        await Assert
            .That(
                exit
                    is EffectExit<string, int>.Defected
                    {
                        Exception: ResourceReleaseException<string, int>
                        {
                            UseOutcome: ResourceUseOutcome<string, int>.Returned
                            {
                                Exit: EffectExit<string, int>.Failed { Failure: "expired" }
                            },
                        },
                    }
            )
            .IsTrue();
        var ownerFault = ((EffectExit<string, int>.Defected)exit).Exception.InnerException!;
        await Assert
            .That(
                ReferenceEquals(DeadlineOwnerFaultAssertions.Leaves(ownerFault).Single(), failure)
            )
            .IsTrue();
    }

    /// <summary>Terminal outcomes retained when independent owner cleanup fails</summary>
    /// <param name="outcome">Succeeded failed or defected completed outcome</param>
    /// <param name="faults">Notification and disposal fault selection</param>
    /// <returns>Completion of terminal preservation assertions</returns>
    [Test]
    [Arguments(0, 1)]
    [Arguments(1, 1)]
    [Arguments(2, 1)]
    [Arguments(0, 2)]
    [Arguments(1, 2)]
    [Arguments(2, 2)]
    [Arguments(0, 3)]
    [Arguments(1, 3)]
    [Arguments(2, 3)]
    public async Task Owner_cleanup_preserves_the_completed_terminal_exit(int outcome, int faults)
    {
        var clock = new ManualTimeProvider();
        var notificationFault = new InvalidOperationException("notification");
        var disposalFault = new InvalidOperationException("disposal");
        using var notification = new DeadlineNotificationBarrier(notificationFault);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource();
        var completed = DeadlineOwnerFaultAssertions.TerminalExit(outcome);
        Effect<NoRequirements, string, int> effect = new(
            async (_, _, token) =>
            {
                notification.Register(token);
                entered.SetResult();
                await finish.Task.ConfigureAwait(false);
                return completed;
            }
        );
        var run = new EffectRuntime<NoRequirements>(
            NoRequirements.Shared,
            clock,
            new RecordingDeadlineDiagnostics()
        )
            .Run(
                effect,
                Deadline.FromBudget(clock, TimeSpan.FromSeconds(1)),
                _ => "expired",
                CancellationToken.None
            )
            .AsTask();
        await ExecutionBarrier.WaitFor(entered.Task, run);
        var timer = clock.Timers.Single();
        var expected = new List<Exception>();
        if ((faults & 1) != 0)
        {
            expected.Add(notificationFault);
            clock.Advance(TimeSpan.FromSeconds(1));
            await ExecutionBarrier.WaitFor(notification.Entered.Task, run);
        }
        if ((faults & 2) != 0)
        {
            expected.Add(disposalFault);
            timer.DisposeFailure = disposalFault;
        }
        finish.SetResult();
        await ExecutionBarrier.WaitFor(timer.DisposeStarted.Task, run);
        notification.Release.Set();
        var exit = await run;

        await DeadlineOwnerFaultAssertions.Preserves(exit, completed, expected.ToArray());
        if (faults == 2)
            await Assert
                .That(
                    ReferenceEquals(
                        ((EffectExit<string, int>.Defected)exit).Exception.InnerException,
                        disposalFault
                    )
                )
                .IsTrue();
        await Assert.That(notification.Calls).IsEqualTo(faults == 2 ? 0 : 1);
        await Assert.That(timer.IsDisposed).IsTrue();
    }
}
