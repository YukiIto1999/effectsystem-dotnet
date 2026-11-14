using EffectSystem.Domain;

namespace EffectSystem.Tests;

/// <summary>Effect holding a throwing token callback while a parent cancellation source races its completion</summary>
internal sealed class ParentCancellationScenario : IDisposable
{
    /// <summary>Signal after the effect registered its callback</summary>
    private readonly TaskCompletionSource entered = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );

    /// <summary>Completion gate for the effect</summary>
    private readonly TaskCompletionSource finish = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );

    /// <summary>Deadline failure mapping invocation count</summary>
    private int mapped;

    /// <summary>Started runtime execution</summary>
    private Task<EffectExit<string, int>>? run;

    /// <summary>Scenario with one effect callback and one parent delivery path</summary>
    /// <param name="path">Synchronous Cancel, CancelAsync, or parent timer callback delivery selector</param>
    /// <param name="result">Original exit returned by the effect after its gate opens</param>
    /// <param name="holdCallback">Effect callback held until the notification gate is released</param>
    internal ParentCancellationScenario(int path, EffectExit<string, int> result, bool holdCallback)
    {
        Result = result;
        Parent = new ParentCancellationTrigger(path);
        Notification = new DeadlineNotificationBarrier(Sentinel);
        if (!holdCallback)
            Notification.Release.Set();
    }

    /// <summary>Runtime clock and timer factory</summary>
    /// <value>Clock created for this scenario</value>
    internal ManualTimeProvider Clock { get; } = new();

    /// <summary>Original exception thrown by the effect callback</summary>
    /// <value>Exception instance expected to remain identifiable</value>
    internal InvalidOperationException Sentinel { get; } = new("effect callback");

    /// <summary>Effect callback registered on the runtime token</summary>
    /// <value>Callback gate and invocation counter</value>
    internal DeadlineNotificationBarrier Notification { get; }

    /// <summary>Parent cancellation supplied to the runtime</summary>
    /// <value>Parent source with the selected delivery path</value>
    internal ParentCancellationTrigger Parent { get; }

    /// <summary>Original exit returned by the effect</summary>
    /// <value>Exit instance expected to remain identifiable</value>
    internal EffectExit<string, int> Result { get; }

    /// <summary>Deadline failure mappings requested by the runtime</summary>
    /// <value>Number of onDeadlineExceeded invocations</value>
    internal int Mapped => Volatile.Read(ref mapped);

    /// <summary>Runtime execution after <see cref="Start" /></summary>
    /// <value>Task completing with the classified exit</value>
    /// <exception cref="InvalidOperationException">Execution that has not been started</exception>
    internal Task<EffectExit<string, int>> Run => run ?? throw new InvalidOperationException();

    /// <summary>Single timer created by the runtime for the deadline</summary>
    /// <value>Timer record for the started execution</value>
    internal ManualTimeProvider.ManualTimer Timer => Clock.Timers.Single();

    /// <summary>Runtime execution held inside the effect after its callback registration</summary>
    /// <returns>Completion after the effect registered its callback</returns>
    internal async Task Start()
    {
        Effect<NoRequirements, string, int> effect = new(
            async (_, _, token) =>
            {
                Notification.Register(token);
                entered.SetResult();
                await finish.Task.ConfigureAwait(false);
                return Result;
            }
        );
        run = new EffectRuntime<NoRequirements>(
            NoRequirements.Shared,
            Clock,
            new RecordingDeadlineDiagnostics()
        )
            .Run(
                effect,
                Deadline.FromBudget(Clock, TimeSpan.FromSeconds(10)),
                _ =>
                {
                    Interlocked.Increment(ref mapped);
                    return "expired";
                },
                Parent.Token
            )
            .AsTask();
        await ExecutionBarrier.WaitFor(entered.Task, run).ConfigureAwait(false);
    }

    /// <summary>Observation of the effect callback entry bounded by execution completion</summary>
    /// <returns>Completion after the callback started</returns>
    internal Task WaitForCallback() => ExecutionBarrier.WaitFor(Notification.Entered.Task, Run);

    /// <summary>Observation of the owner releasing its timer bounded by execution completion</summary>
    /// <returns>Completion after timer disposal started</returns>
    internal Task WaitForTimerDisposal() =>
        ExecutionBarrier.WaitFor(Timer.DisposeStarted.Task, Run);

    /// <summary>Completion of the effect with its original exit</summary>
    internal void Finish() => finish.SetResult();

    /// <inheritdoc />
    public void Dispose()
    {
        Notification.Dispose();
        Parent.Dispose();
    }
}
