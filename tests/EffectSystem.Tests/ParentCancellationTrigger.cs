namespace EffectSystem.Tests;

/// <summary>Parent cancellation source with a selectable delivery path to the runtime</summary>
internal sealed class ParentCancellationTrigger : IDisposable
{
    /// <summary>Synchronous Cancel delivery path selector</summary>
    internal const int SynchronousPath = 0;

    /// <summary>CancelAsync delivery path selector</summary>
    internal const int AsynchronousPath = 1;

    /// <summary>Timer callback delivery path selector</summary>
    internal const int TimerPath = 2;

    /// <summary>Delay owned by the parent source on the timer delivery path</summary>
    private static readonly TimeSpan TimerDelay = TimeSpan.FromSeconds(5);

    /// <summary>Clock whose timer callback cancels the parent source on the timer delivery path</summary>
    private readonly ManualTimeProvider clock = new();

    /// <summary>Selected delivery path</summary>
    private readonly int path;

    /// <summary>Parent cancellation owner</summary>
    private readonly CancellationTokenSource source;

    /// <summary>Parent source for one delivery path</summary>
    /// <param name="path">Synchronous Cancel, CancelAsync, or timer callback delivery selector</param>
    /// <exception cref="ArgumentOutOfRangeException">Unknown delivery path selector</exception>
    internal ParentCancellationTrigger(int path)
    {
        if (path is not (SynchronousPath or AsynchronousPath or TimerPath))
            throw new ArgumentOutOfRangeException(nameof(path));
        this.path = path;
        source =
            path == TimerPath
                ? new CancellationTokenSource(TimerDelay, clock)
                : new CancellationTokenSource();
    }

    /// <summary>Parent cancellation notification supplied to the runtime</summary>
    /// <value>Token of the parent source</value>
    internal CancellationToken Token => source.Token;

    /// <summary>Cancellation through the selected delivery path</summary>
    /// <returns>Original exception that reached the canceling caller or the timer callback boundary, otherwise null</returns>
    internal Task<Exception?> Cancel() =>
        path switch
        {
            AsynchronousPath => CancelAsynchronously(),
            TimerPath => Task.FromResult(Capture(() => clock.Advance(TimerDelay))),
            _ => Task.FromResult(Capture(source.Cancel)),
        };

    /// <summary>Synchronous cancellation observed at the caller boundary</summary>
    /// <param name="cancel">Synchronous cancellation delivery</param>
    /// <returns>Original exception thrown by the delivery, otherwise null</returns>
    private static Exception? Capture(Action cancel)
    {
        try
        {
            cancel();
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    /// <summary>Awaited cancellation observed at the caller boundary</summary>
    /// <returns>Original exception from the cancellation task, otherwise null</returns>
    private async Task<Exception?> CancelAsynchronously()
    {
        try
        {
            await source.CancelAsync().ConfigureAwait(false);
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    /// <inheritdoc />
    public void Dispose() => source.Dispose();
}
