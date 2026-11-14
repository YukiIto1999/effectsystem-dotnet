using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>Original deadline and awaited noncancelable resource cleanup</summary>
public sealed class DeadlineReleaseContract
{
    /// <summary>Cleanup completion after owned expiration with parent priority</summary>
    /// <param name="cancelParentDuringRelease">Parent cancellation while cleanup remains blocked</param>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task AcquireRelease_retains_the_deadline_and_awaits_cleanup_after_cancellation(
        bool cancelParentDuringRelease
    )
    {
        var clock = new ManualTimeProvider();
        var diagnostics = new RecordingDeadlineDiagnostics();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(10));
        var probe = new DeadlineReleaseProbe(clock);
        using var parent = new CancellationTokenSource();
        var callbacks = new List<Deadline>();
        var run = new EffectRuntime<NoRequirements>(NoRequirements.Shared, clock, diagnostics)
            .Run(
                probe.Create(),
                deadline,
                expired =>
                {
                    callbacks.Add(expired);
                    return "expired";
                },
                parent.Token
            )
            .AsTask();
        await ExecutionBarrier.WaitFor(probe.UseEntered.Task, run);
        clock.Advance(TimeSpan.FromSeconds(8));
        await ExecutionBarrier.WaitFor(probe.ReleaseEntered.Task, run);
        if (cancelParentDuringRelease)
            await parent.CancelAsync();
        clock.Advance(TimeSpan.FromSeconds(3));
        var completedBeforeRelease = run.IsCompleted;
        var diagnosticsBeforeRelease = diagnostics.Overruns.Count;
        probe.ReleaseGate.SetResult();
        var exit = await run;

        await Assert.That(completedBeforeRelease).IsFalse();
        await Assert.That(diagnosticsBeforeRelease).IsEqualTo(0);
        await Assert.That(probe.Releases).IsEqualTo(1);
        await Assert.That(ReferenceEquals(probe.Released, probe.Acquired)).IsTrue();
        await Assert.That(probe.Observed.Count).IsEqualTo(3);
        await Assert.That(probe.Observed.All(value => value == deadline)).IsTrue();
        await Assert
            .That(
                cancelParentDuringRelease
                    ? exit is EffectExit<string, int>.Canceled
                    : exit is EffectExit<string, int>.Failed { Failure: "expired" }
            )
            .IsTrue();
        await Assert.That(callbacks.Count).IsEqualTo(cancelParentDuringRelease ? 0 : 1);
        if (!cancelParentDuringRelease)
            await Assert.That(callbacks[0]).IsEqualTo(deadline);
        await Assert
            .That(diagnostics.Overruns.Single())
            .IsEqualTo((deadline, TimeSpan.FromSeconds(3)));
    }
}
