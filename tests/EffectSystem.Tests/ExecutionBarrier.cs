namespace EffectSystem.Tests;

/// <summary>Deterministic barrier waits bounded by execution completion</summary>
internal static class ExecutionBarrier
{
    /// <summary>Barrier observation without hanging after premature execution completion</summary>
    /// <param name="signal">Expected phase transition</param>
    /// <param name="execution">Execution required to reach the phase</param>
    /// <returns>Completion after the signal</returns>
    /// <exception cref="InvalidOperationException">Execution completion before the required phase</exception>
    internal static async Task WaitFor(Task signal, Task execution)
    {
        await Task.WhenAny(signal, execution).ConfigureAwait(false);
        if (!signal.IsCompleted)
            throw new InvalidOperationException();
        await signal.ConfigureAwait(false);
    }

    /// <summary>Asynchronous cancellation notification before token observation</summary>
    /// <param name="execution">Execution required to notify cancellation</param>
    /// <param name="token">Runtime token awaiting notification</param>
    /// <returns>Completion after the notification barrier</returns>
    internal static async Task WaitForCancellation(Task execution, CancellationToken token)
    {
        var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = token.Register(() => signal.TrySetResult());
        await WaitFor(signal.Task, execution).ConfigureAwait(false);
    }
}
