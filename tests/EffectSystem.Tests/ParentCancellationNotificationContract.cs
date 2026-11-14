using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>Parent cancellation notified through the runtime-owned effect token</summary>
public sealed class ParentCancellationNotificationContract
{
    /// <summary>Effect callback fault returned by the run instead of reaching the parent boundary</summary>
    /// <param name="path">Synchronous Cancel, CancelAsync, or parent timer callback delivery</param>
    /// <returns>Completion of parent boundary and run outcome assertions</returns>
    [Test]
    [Arguments(ParentCancellationTrigger.SynchronousPath)]
    [Arguments(ParentCancellationTrigger.AsynchronousPath)]
    [Arguments(ParentCancellationTrigger.TimerPath)]
    public async Task Parent_cancellation_keeps_the_effect_callback_fault_out_of_the_canceling_boundary(
        int path
    )
    {
        using var scenario = new ParentCancellationScenario(
            path,
            new EffectExit<string, int>.Canceled(),
            false
        );
        await scenario.Start();

        var parentFault = await scenario.Parent.Cancel();
        await scenario.WaitForCallback();
        scenario.Finish();
        var exit = await scenario.Run;

        await Assert.That(parentFault).IsNull();
        await DeadlineOwnerFaultAssertions.Preserves(exit, scenario.Result, scenario.Sentinel);
        await Assert.That(scenario.Notification.Calls).IsEqualTo(1);
        await Assert.That(scenario.Mapped).IsEqualTo(0);
        await Assert.That(scenario.Timer.IsDisposed).IsTrue();
    }

    /// <summary>Completed exit and callback fault retained while the runtime awaits the notification</summary>
    /// <param name="outcome">Succeeded failed or defected outcome selector</param>
    /// <param name="path">Synchronous Cancel, CancelAsync, or parent timer callback delivery</param>
    /// <returns>Completion of notification lifetime and outcome assertions</returns>
    [Test]
    [Arguments(0, ParentCancellationTrigger.SynchronousPath)]
    [Arguments(1, ParentCancellationTrigger.SynchronousPath)]
    [Arguments(2, ParentCancellationTrigger.SynchronousPath)]
    [Arguments(0, ParentCancellationTrigger.AsynchronousPath)]
    [Arguments(1, ParentCancellationTrigger.AsynchronousPath)]
    [Arguments(2, ParentCancellationTrigger.AsynchronousPath)]
    [Arguments(0, ParentCancellationTrigger.TimerPath)]
    [Arguments(1, ParentCancellationTrigger.TimerPath)]
    [Arguments(2, ParentCancellationTrigger.TimerPath)]
    public async Task Parent_cancellation_racing_completion_awaits_the_callback_and_keeps_the_completed_exit(
        int outcome,
        int path
    )
    {
        using var scenario = new ParentCancellationScenario(
            path,
            DeadlineOwnerFaultAssertions.TerminalExit(outcome),
            true
        );

        var (parentFault, returnedBeforeNotification, exit) = await RaceCompletion(scenario, null);

        await Assert.That(parentFault).IsNull();
        await Assert.That(returnedBeforeNotification).IsFalse();
        await DeadlineOwnerFaultAssertions.Preserves(exit, scenario.Result, scenario.Sentinel);
        await Assert.That(scenario.Notification.Calls).IsEqualTo(1);
        await Assert.That(scenario.Mapped).IsEqualTo(0);
        await Assert.That(scenario.Timer.IsDisposed).IsTrue();
    }

    /// <summary>Independent callback and timer disposal faults retained with the completed exit</summary>
    /// <param name="path">Synchronous Cancel, CancelAsync, or parent timer callback delivery</param>
    /// <returns>Completion of independent fault identity assertions</returns>
    [Test]
    [Arguments(ParentCancellationTrigger.SynchronousPath)]
    [Arguments(ParentCancellationTrigger.AsynchronousPath)]
    [Arguments(ParentCancellationTrigger.TimerPath)]
    public async Task Parent_notification_and_timer_disposal_faults_are_both_retained(int path)
    {
        var disposalFault = new InvalidOperationException("disposal");
        using var scenario = new ParentCancellationScenario(
            path,
            new EffectExit<string, int>.Succeeded(7),
            true
        );

        var (parentFault, _, exit) = await RaceCompletion(scenario, disposalFault);

        await Assert.That(parentFault).IsNull();
        await DeadlineOwnerFaultAssertions.Preserves(
            exit,
            scenario.Result,
            scenario.Sentinel,
            disposalFault
        );
        await Assert.That(scenario.Notification.Calls).IsEqualTo(1);
        await Assert.That(scenario.Timer.IsDisposed).IsTrue();
    }

    /// <summary>Parent cancellation after owner teardown began without notifying the completed effect</summary>
    /// <param name="path">Synchronous Cancel, CancelAsync, or parent timer callback delivery</param>
    /// <returns>Completion of late notification assertions</returns>
    [Test]
    [Arguments(ParentCancellationTrigger.SynchronousPath)]
    [Arguments(ParentCancellationTrigger.AsynchronousPath)]
    [Arguments(ParentCancellationTrigger.TimerPath)]
    public async Task Parent_cancellation_after_teardown_began_does_not_notify_the_completed_effect(
        int path
    )
    {
        using var scenario = new ParentCancellationScenario(
            path,
            new EffectExit<string, int>.Succeeded(7),
            false
        );
        var teardownGate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        await scenario.Start();
        scenario.Timer.DisposeCompletion = teardownGate.Task;
        scenario.Finish();
        await scenario.WaitForTimerDisposal();

        var parentFault = await scenario.Parent.Cancel();
        teardownGate.SetResult();
        var exit = await scenario.Run;

        await Assert.That(parentFault).IsNull();
        await Assert.That(scenario.Notification.Calls).IsEqualTo(0);
        await Assert.That(ReferenceEquals(exit, scenario.Result)).IsTrue();
        await Assert.That(scenario.Timer.IsDisposed).IsTrue();
    }

    /// <summary>One callback invocation and parent priority whichever source cancels first</summary>
    /// <param name="parentFirst">Parent cancellation before deadline expiry</param>
    /// <returns>Completion of single notification assertions</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Parent_and_deadline_cancellation_notify_the_effect_callback_once(
        bool parentFirst
    )
    {
        using var scenario = new ParentCancellationScenario(
            ParentCancellationTrigger.SynchronousPath,
            new EffectExit<string, int>.Canceled(),
            false
        );
        await scenario.Start();

        Exception? parentFault;
        if (parentFirst)
        {
            parentFault = await scenario.Parent.Cancel();
            scenario.Clock.Advance(TimeSpan.FromSeconds(10));
        }
        else
        {
            scenario.Clock.Advance(TimeSpan.FromSeconds(10));
            await scenario.WaitForCallback();
            parentFault = await scenario.Parent.Cancel();
        }

        await scenario.WaitForCallback();
        scenario.Finish();
        var exit = await scenario.Run;

        await Assert.That(parentFault).IsNull();
        await DeadlineOwnerFaultAssertions.Preserves(exit, scenario.Result, scenario.Sentinel);
        await Assert.That(scenario.Notification.Calls).IsEqualTo(1);
        await Assert.That(scenario.Mapped).IsEqualTo(0);
    }

    /// <summary>Parent cancellation while the effect callback is held and the effect then completes</summary>
    /// <param name="scenario">Scenario whose effect callback is held</param>
    /// <param name="disposalFault">Optional original timer disposal exception</param>
    /// <returns>Parent boundary fault, early return observation, and the exit after the callback was released</returns>
    private static async Task<(
        Exception? ParentFault,
        bool ReturnedBeforeNotification,
        EffectExit<string, int> Exit
    )> RaceCompletion(ParentCancellationScenario scenario, Exception? disposalFault)
    {
        await scenario.Start();
        scenario.Timer.DisposeFailure = disposalFault;
        var cancellation = Task.Run(() => scenario.Parent.Cancel());
        await scenario.WaitForCallback();
        scenario.Finish();
        await scenario.WaitForTimerDisposal();
        var returnedBeforeNotification = scenario.Run.IsCompleted;
        scenario.Notification.Release.Set();
        return (await cancellation, returnedBeforeNotification, await scenario.Run);
    }
}
