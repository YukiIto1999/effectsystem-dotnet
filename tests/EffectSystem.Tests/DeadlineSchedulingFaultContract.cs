using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>Owned scheduling defects distinct from actual deadline expiry</summary>
public sealed class DeadlineSchedulingFaultContract
{
    /// <summary>Cooperative work cancellation after a failed timer wakeup</summary>
    /// <param name="fault">Clock exception change exception or rejected change</param>
    /// <param name="cancelParent">Parent cancellation before effect completion</param>
    /// <returns>Completion of cooperative attribution assertions</returns>
    [Test]
    [Arguments(0, false)]
    [Arguments(1, false)]
    [Arguments(2, false)]
    [Arguments(0, true)]
    [Arguments(1, true)]
    [Arguments(2, true)]
    public async Task Rearm_failure_stops_work_without_claiming_deadline_expiry(
        int fault,
        bool cancelParent
    )
    {
        var clock = new ManualTimeProvider();
        var failure = new InvalidOperationException("rearm");
        using var parent = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var effect = CooperativeEffect(entered, stopped, finish);
        var mapped = 0;
        var run = new EffectRuntime<NoRequirements>(
            NoRequirements.Shared,
            clock,
            new RecordingDeadlineDiagnostics()
        )
            .Run(
                effect,
                Deadline.FromBudget(clock, TimeSpan.FromSeconds(10)),
                _ =>
                {
                    mapped++;
                    return "expired";
                },
                parent.Token
            )
            .AsTask();
        await ExecutionBarrier.WaitFor(entered.Task, run);
        var timer = clock.Timers.Single();
        if (fault == 0)
            clock.ClockFailure = failure;
        else if (fault == 1)
            timer.ChangeFailure = failure;
        else
            timer.RejectChange = true;
        timer.FireEarly();
        clock.ClockFailure = null;
        await ExecutionBarrier.WaitFor(stopped.Task, run);
        if (cancelParent)
            await parent.CancelAsync();
        finish.SetResult();
        var exit = await run;

        await Assert.That(mapped).IsEqualTo(0);
        await Assert.That(timer.IsDisposed).IsTrue();
        await AssertSchedulingExit(exit, fault, cancelParent, failure);
    }

    /// <summary>Scheduling defect attribution with preservation of parent cancellation</summary>
    /// <param name="exit">Observed runtime exit</param>
    /// <param name="fault">Clock exception change exception or rejected change</param>
    /// <param name="cancelParent">Parent cancellation before completion</param>
    /// <param name="failure">Original injected exception</param>
    /// <returns>Completion of attribution and exception identity assertions</returns>
    private static async Task AssertSchedulingExit(
        EffectExit<string, int> exit,
        int fault,
        bool cancelParent,
        Exception failure
    )
    {
        if (cancelParent)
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
                                    Exit: EffectExit<string, int>.Canceled
                                },
                            },
                        }
                )
                .IsTrue();
            if (fault != 2)
                await Assert
                    .That(
                        ReferenceEquals(
                            ((EffectExit<string, int>.Defected)exit).Exception.InnerException,
                            failure
                        )
                    )
                    .IsTrue();
            return;
        }
        await Assert.That(exit is EffectExit<string, int>.Defected).IsTrue();
        var actual = ((EffectExit<string, int>.Defected)exit).Exception;
        if (fault == 2)
            await Assert
                .That(
                    actual
                        is not OperationCanceledException
                            and not UnattributedCancellationException
                            and not ResourceReleaseException<string, int>
                )
                .IsTrue();
        else
            await Assert.That(ReferenceEquals(actual, failure)).IsTrue();
    }

    /// <summary>Timer allocation fault without deadline mapping or notification escape</summary>
    /// <returns>Completion of timer allocation fault assertions</returns>
    [Test]
    public async Task Timer_creation_failure_returns_the_original_owned_defect()
    {
        var failure = new InvalidOperationException("create timer");
        var clock = new ManualTimeProvider { CreateFailure = failure };
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(10));
        var mapped = 0;
        var starts = 0;
        Effect<NoRequirements, string, int> effect = new(
            async (_, _, token) =>
            {
                starts++;
                await new TaskCompletionSource().Task.WaitAsync(token).ConfigureAwait(false);
                return new EffectExit<string, int>.Succeeded(7);
            }
        );
        var exit = await new EffectRuntime<NoRequirements>(
            NoRequirements.Shared,
            clock,
            new RecordingDeadlineDiagnostics()
        ).Run(
            effect,
            deadline,
            _ =>
            {
                mapped++;
                return "expired";
            },
            CancellationToken.None
        );

        await Assert
            .That(
                exit is EffectExit<string, int>.Defected { Exception: var actual }
                    && ReferenceEquals(actual, failure)
            )
            .IsTrue();
        await Assert.That(mapped).IsEqualTo(0);
        await Assert.That(clock.Timers.Count).IsEqualTo(0);
        await Assert.That(starts).IsEqualTo(0);
    }

    /// <summary>Cancellation observation before independently controlled canceled completion</summary>
    /// <param name="entered">Effect entry signal</param>
    /// <param name="stopped">Cooperative cancellation observation</param>
    /// <param name="finish">Completion gate after cancellation</param>
    /// <returns>Effect with a real cancellable wait</returns>
    private static Effect<NoRequirements, string, int> CooperativeEffect(
        TaskCompletionSource entered,
        TaskCompletionSource stopped,
        TaskCompletionSource finish
    ) =>
        new(
            async (_, _, token) =>
            {
                entered.SetResult();
                try
                {
                    await new TaskCompletionSource().Task.WaitAsync(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    stopped.SetResult();
                    await finish.Task.ConfigureAwait(false);
                    throw;
                }
                return new EffectExit<string, int>.Succeeded(7);
            }
        );
}
