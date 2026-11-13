namespace EffectSystem.Tests;

/// <summary>Real token callback held until explicit notification completion</summary>
/// <param name="failure">Optional original callback exception</param>
internal sealed class DeadlineNotificationBarrier(Exception? failure) : IDisposable
{
    /// <summary>Registered consumer callback ownership</summary>
    private CancellationTokenRegistration registration;

    /// <summary>Callback invocation count</summary>
    private int calls;

    /// <summary>Callback entry barrier</summary>
    /// <value>Signal after the callback starts</value>
    internal TaskCompletionSource Entered { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Callback completion gate</summary>
    /// <value>Permission for the callback to return or throw</value>
    internal ManualResetEventSlim Release { get; } = new(false);

    /// <summary>Observed callback invocation count</summary>
    /// <value>Number of real token callback invocations</value>
    internal int Calls => Volatile.Read(ref calls);

    /// <summary>Consumer callback registration on the runtime token</summary>
    /// <param name="token">Execution cancellation token</param>
    internal void Register(CancellationToken token) => registration = token.Register(Notify);

    /// <summary>Controlled callback completion after entry observation</summary>
    /// <exception cref="Exception">Configured original notification failure</exception>
    private void Notify()
    {
        Interlocked.Increment(ref calls);
        Entered.TrySetResult();
        if (!Release.Wait(TimeSpan.FromSeconds(30), CancellationToken.None))
            throw new TimeoutException();
        if (failure is not null)
            throw failure;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Release.Set();
        try
        {
            registration.Dispose();
        }
        finally
        {
            Release.Dispose();
        }
    }
}
