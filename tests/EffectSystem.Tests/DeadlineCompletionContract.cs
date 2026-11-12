using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>Terminal outcome stability and measured completion overruns</summary>
public sealed class DeadlineCompletionContract
{
    /// <summary>Original terminal exit after cancellation during execution</summary>
    /// <param name="outcome">Succeeded failed or defected outcome selector</param>
    /// <param name="cancelParent">Parent cancellation before completion</param>
    /// <param name="overrun">Completion after the absolute deadline</param>
    [Test]
    [Arguments(0, false, false)]
    [Arguments(1, false, false)]
    [Arguments(2, false, false)]
    [Arguments(0, true, false)]
    [Arguments(1, true, false)]
    [Arguments(2, true, false)]
    [Arguments(0, false, true)]
    [Arguments(1, false, true)]
    [Arguments(2, false, true)]
    [Arguments(0, true, true)]
    [Arguments(1, true, true)]
    [Arguments(2, true, true)]
    public async Task Terminal_exits_are_not_rewritten_by_late_cancellation(int outcome, bool cancelParent, bool overrun)
    {
        var clock = new ManualTimeProvider();
        var diagnostics = new RecordingDeadlineDiagnostics();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(10));
        using var parent = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var expected = TerminalExit(outcome);
        Effect<NoRequirements, string, int> effect = new(async (_, _, _) =>
        {
            entered.SetResult();
            await finish.Task.ConfigureAwait(false);
            return expected;
        });
        var callbacks = 0;
        var run = new EffectRuntime<NoRequirements>(NoRequirements.Shared, clock, diagnostics)
            .Run(effect, deadline, _ => { callbacks++; return "expired"; }, parent.Token).AsTask();
        await ExecutionBarrier.WaitFor(entered.Task, run);
        if (overrun)
            clock.Advance(TimeSpan.FromSeconds(13));
        if (cancelParent)
            await parent.CancelAsync();
        var diagnosticsBeforeCompletion = diagnostics.Overruns.Count;
        finish.SetResult();
        var exit = await run;

        await Assert.That(ReferenceEquals(exit, expected)).IsTrue();
        await Assert.That(diagnosticsBeforeCompletion).IsEqualTo(0);
        await Assert.That(callbacks).IsEqualTo(0);
        await Assert.That(diagnostics.Overruns.Count).IsEqualTo(overrun ? 1 : 0);
        if (overrun)
            await Assert.That(diagnostics.Overruns.Single()).IsEqualTo((deadline, TimeSpan.FromSeconds(3)));
        await Assert.That(clock.Timers.Count).IsEqualTo(1);
        await Assert.That(clock.Timers[0].IsDisposed).IsTrue();
    }

    /// <summary>No diagnostics from time passing after completed execution</summary>
    [Test]
    public async Task Completed_success_is_not_an_overrun_when_the_clock_later_passes_its_deadline()
    {
        var clock = new ManualTimeProvider();
        var diagnostics = new RecordingDeadlineDiagnostics();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(10));
        using var parent = new CancellationTokenSource();
        var effect = new EffectContext<NoRequirements, string>().Succeed(7);
        var callbacks = 0;
        var exit = await new EffectRuntime<NoRequirements>(NoRequirements.Shared, clock, diagnostics)
            .Run(effect, deadline, _ => { callbacks++; return "expired"; }, parent.Token);
        clock.Advance(TimeSpan.FromSeconds(15));
        await parent.CancelAsync();

        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 7 }).IsTrue();
        await Assert.That(callbacks).IsEqualTo(0);
        await Assert.That(diagnostics.Overruns.Count).IsEqualTo(0);
        await Assert.That(clock.Timers[0].IsDisposed).IsTrue();
    }

    /// <summary>Completion lateness independent of timer callback delivery</summary>
    [Test]
    public async Task Overrun_uses_the_completion_clock_even_without_a_timer_wakeup()
    {
        var clock = new ManualTimeProvider();
        var diagnostics = new RecordingDeadlineDiagnostics();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(10));
        var effect = new EffectContext<NoRequirements, string>().Try(
            (_, _, _) =>
            {
                clock.SetUtcNow(ManualTimeProvider.Origin.AddSeconds(13));
                return new ValueTask<int>(7);
            },
            _ => throw new InvalidOperationException());
        var callbacks = 0;
        var exit = await new EffectRuntime<NoRequirements>(NoRequirements.Shared, clock, diagnostics)
            .Run(effect, deadline, _ => { callbacks++; return "expired"; }, CancellationToken.None);

        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 7 }).IsTrue();
        await Assert.That(callbacks).IsEqualTo(0);
        await Assert.That(diagnostics.Overruns.Single()).IsEqualTo((deadline, TimeSpan.FromSeconds(3)));
    }

    /// <summary>Independently constructed noncanceled terminal outcome</summary>
    /// <param name="outcome">Succeeded failed or defected outcome selector</param>
    /// <returns>Expected terminal exit instance</returns>
    /// <exception cref="ArgumentOutOfRangeException">Unknown test outcome selector</exception>
    private static EffectExit<string, int> TerminalExit(int outcome) => outcome switch
    {
        0 => new EffectExit<string, int>.Succeeded(7),
        1 => new EffectExit<string, int>.Failed("business failure"),
        2 => new EffectExit<string, int>.Defected(new InvalidOperationException()),
        _ => throw new ArgumentOutOfRangeException(nameof(outcome)),
    };
}
