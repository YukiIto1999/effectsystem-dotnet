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
        bool cancelParentDuringRelease)
    {
        var clock = new ManualTimeProvider();
        var diagnostics = new RecordingDeadlineDiagnostics();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(10));
        var observed = new List<Deadline>();
        var fx = new EffectContext<NoRequirements, string>();
        using var parent = new CancellationTokenSource();
        var useEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releases = 0;
        var acquired = new object();
        object? released = null;
        var effect = fx.AcquireRelease(
            fx.Try((_, current, _) =>
            {
                observed.Add(current);
                clock.Advance(TimeSpan.FromSeconds(1));
                return new ValueTask<object>(acquired);
            }, _ => throw new InvalidOperationException()),
            async (resource, current) =>
            {
                releases++;
                released = resource;
                observed.Add(current);
                releaseEntered.SetResult();
                await releaseGate.Task.ConfigureAwait(false);
            },
            _ => fx.Try<int>(async (_, current, token) =>
            {
                observed.Add(current);
                clock.Advance(TimeSpan.FromSeconds(1));
                useEntered.SetResult();
                await new TaskCompletionSource().Task.WaitAsync(token).ConfigureAwait(false);
                return 1;
            }, _ => throw new InvalidOperationException()));
        var callbacks = new List<Deadline>();
        var run = new EffectRuntime<NoRequirements>(NoRequirements.Shared, clock, diagnostics)
            .Run(effect, deadline, expired => { callbacks.Add(expired); return "expired"; }, parent.Token).AsTask();
        await ExecutionBarrier.WaitFor(useEntered.Task, run);
        clock.Advance(TimeSpan.FromSeconds(8));
        await ExecutionBarrier.WaitFor(releaseEntered.Task, run);
        if (cancelParentDuringRelease)
            await parent.CancelAsync();
        clock.Advance(TimeSpan.FromSeconds(3));
        var completedBeforeRelease = run.IsCompleted;
        var diagnosticsBeforeRelease = diagnostics.Overruns.Count;
        releaseGate.SetResult();
        var exit = await run;

        await Assert.That(completedBeforeRelease).IsFalse();
        await Assert.That(diagnosticsBeforeRelease).IsEqualTo(0);
        await Assert.That(releases).IsEqualTo(1);
        await Assert.That(ReferenceEquals(released, acquired)).IsTrue();
        await Assert.That(observed.Count).IsEqualTo(3);
        await Assert.That(observed.All(value => value == deadline)).IsTrue();
        await Assert.That(cancelParentDuringRelease ? exit is EffectExit<string, int>.Canceled :
            exit is EffectExit<string, int>.Failed { Failure: "expired" }).IsTrue();
        await Assert.That(callbacks.Count).IsEqualTo(cancelParentDuringRelease ? 0 : 1);
        if (!cancelParentDuringRelease)
            await Assert.That(callbacks[0]).IsEqualTo(deadline);
        await Assert.That(diagnostics.Overruns.Single()).IsEqualTo((deadline, TimeSpan.FromSeconds(3)));
    }
}
