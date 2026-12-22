using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>Deadline ownership and parent cancellation attribution</summary>
public sealed class DeadlineCancellationContract
{
    /// <summary>Preflight rejection before any effect callback</summary>
    /// <param name="budgetTicks">Remaining budget at entry</param>
    /// <param name="cancelParent">Parent cancellation before execution</param>
    [Test]
    [Arguments(-1L, false)]
    [Arguments(0L, false)]
    [Arguments(-1L, true)]
    [Arguments(0L, true)]
    [Arguments(1L, true)]
    [Arguments(long.MinValue, false)]
    public async Task Expired_or_parent_canceled_runs_start_no_work(
        long budgetTicks,
        bool cancelParent
    )
    {
        var clock = new ManualTimeProvider();
        var diagnostics = new RecordingDeadlineDiagnostics();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromTicks(budgetTicks));
        using var parent = new CancellationTokenSource();
        if (cancelParent)
            await parent.CancelAsync();
        var starts = 0;
        var callbacks = new List<Deadline>();
        var effect = new EffectContext<NoRequirements, string>().Sync(() => ++starts);
        var exit = await new EffectRuntime<NoRequirements>(
            NoRequirements.Shared,
            clock,
            diagnostics
        ).Run(
            effect,
            deadline,
            expired =>
            {
                callbacks.Add(expired);
                return "expired";
            },
            parent.Token
        );

        await Assert.That(starts).IsEqualTo(0);
        await Assert
            .That(
                cancelParent
                    ? exit is EffectExit<string, int>.Canceled
                    : exit is EffectExit<string, int>.Failed { Failure: "expired" }
            )
            .IsTrue();
        await Assert.That(callbacks.Count).IsEqualTo(cancelParent ? 0 : 1);
        if (!cancelParent)
            await Assert.That(callbacks[0]).IsEqualTo(deadline);
    }

    /// <summary>Parent priority over deadline ownership at canceled completion</summary>
    /// <param name="throwCancellation">Thrown cancellation instead of a returned canceled exit</param>
    /// <param name="cancelParent">Parent cancellation at the completion barrier</param>
    [Test]
    [Arguments(false, false)]
    [Arguments(true, false)]
    [Arguments(false, true)]
    [Arguments(true, true)]
    public async Task Canceled_completion_uses_parent_before_owner(
        bool throwCancellation,
        bool cancelParent
    )
    {
        var clock = new ManualTimeProvider();
        var diagnostics = new RecordingDeadlineDiagnostics();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(10));
        using var parent = new CancellationTokenSource();
        var entered = new TaskCompletionSource<CancellationToken>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Effect<NoRequirements, string, int> effect = new(
            async (_, _, token) =>
            {
                entered.SetResult(token);
                await finish.Task.ConfigureAwait(false);
                if (throwCancellation)
                    throw new OperationCanceledException(token);
                return new EffectExit<string, int>.Canceled();
            }
        );
        var callbacks = new List<Deadline>();
        var run = new EffectRuntime<NoRequirements>(NoRequirements.Shared, clock, diagnostics)
            .Run(
                effect,
                deadline,
                expired =>
                {
                    callbacks.Add(expired);
                    return "expired";
                },
                parent.Token
            )
            .AsTask();
        await ExecutionBarrier.WaitFor(entered.Task, run);
        var executionToken = await entered.Task;
        clock.Advance(TimeSpan.FromSeconds(10));
        await ExecutionBarrier.WaitForCancellation(run, executionToken);
        var ownerCanceled = executionToken.IsCancellationRequested;
        if (cancelParent)
            await parent.CancelAsync();
        finish.SetResult();
        var exit = await run;

        await Assert.That(ownerCanceled).IsTrue();
        await Assert
            .That(
                cancelParent
                    ? exit is EffectExit<string, int>.Canceled
                    : exit is EffectExit<string, int>.Failed { Failure: "expired" }
            )
            .IsTrue();
        await Assert.That(callbacks.Count).IsEqualTo(cancelParent ? 0 : 1);
        if (!cancelParent)
            await Assert.That(callbacks[0]).IsEqualTo(deadline);
        await Assert.That(diagnostics.Overruns.Count).IsEqualTo(0);
    }

    /// <summary>Unrelated canceled tokens retained as dedicated defects</summary>
    [Test]
    public async Task An_unrelated_canceled_token_does_not_claim_runtime_cancellation()
    {
        using var unrelated = new CancellationTokenSource();
        await unrelated.CancelAsync();
        var cancellation = new OperationCanceledException(unrelated.Token);
        var effect = new EffectContext<NoRequirements, string>().Try<int>(
            (_, _, _) => throw cancellation,
            _ => throw new InvalidOperationException()
        );
        var exit = await EffectTestExecution.Run(
            effect,
            NoRequirements.Shared,
            CancellationToken.None
        );

        await Assert
            .That(
                exit
                    is EffectExit<string, int>.Defected
                    {
                        Exception: UnattributedCancellationException
                        {
                            InnerException: var original
                        },
                    }
                    && ReferenceEquals(original, cancellation)
            )
            .IsTrue();
    }

    /// <summary>Unowned returned cancellation without a fabricated original exception</summary>
    [Test]
    public async Task An_unattributed_canceled_exit_is_a_defect_without_an_inner_exception()
    {
        Effect<NoRequirements, string, int> effect = new(
            (_, _, _) =>
                new ValueTask<EffectExit<string, int>>(new EffectExit<string, int>.Canceled())
        );
        var exit = await EffectTestExecution.Run(
            effect,
            NoRequirements.Shared,
            CancellationToken.None
        );

        await Assert
            .That(
                exit
                    is EffectExit<string, int>.Defected
                    {
                        Exception: UnattributedCancellationException { InnerException: null },
                    }
            )
            .IsTrue();
    }
}
