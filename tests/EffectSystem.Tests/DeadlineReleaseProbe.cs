using EffectSystem.Domain;

namespace EffectSystem.Tests;

/// <summary>Resource-use observations and controlled release completion</summary>
/// <param name="clock">Clock advanced during acquisition and use</param>
internal sealed class DeadlineReleaseProbe(ManualTimeProvider clock)
{
    /// <summary>Deadlines observed during acquisition use and release</summary>
    /// <value>Observed deadlines in lifecycle order</value>
    internal List<Deadline> Observed { get; } = [];

    /// <summary>Entry into cancellable resource use</summary>
    /// <value>Asynchronously continued use-entry signal</value>
    internal TaskCompletionSource UseEntered { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Entry into noncancelable release</summary>
    /// <value>Asynchronously continued release-entry signal</value>
    internal TaskCompletionSource ReleaseEntered { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Explicit permission to complete resource release</summary>
    /// <value>Asynchronously continued release-completion gate</value>
    internal TaskCompletionSource ReleaseGate { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Number of resource releases</summary>
    /// <value>Release invocation count</value>
    internal int Releases { get; private set; }

    /// <summary>Resource returned by acquisition</summary>
    /// <value>Stable resource identity</value>
    internal object Acquired { get; } = new();

    /// <summary>Resource received by release</summary>
    /// <value>Released resource or null before release</value>
    internal object? Released { get; private set; }

    /// <summary>Acquisition use and release under one deadline</summary>
    /// <returns>Effect retaining observable resource identity and cleanup barriers</returns>
    internal Effect<NoRequirements, string, int> Create()
    {
        var fx = new EffectContext<NoRequirements, string>();
        return fx.AcquireRelease(
            fx.Try(Acquire, _ => throw new InvalidOperationException()),
            Release,
            UseResource
        );
    }

    /// <summary>Cancellable use of the acquired resource</summary>
    /// <param name="resource">Resource held until release</param>
    /// <returns>Use effect retaining its deadline observation and cancellation wait</returns>
    private Effect<NoRequirements, string, int> UseResource(object resource) =>
        new EffectContext<NoRequirements, string>().Try<int>(
            Use,
            _ => throw new InvalidOperationException()
        );

    /// <summary>Acquisition observation and elapsed time</summary>
    /// <param name="requirements">Empty execution requirements</param>
    /// <param name="deadline">Execution deadline</param>
    /// <param name="token">Execution cancellation notification</param>
    /// <returns>Acquired resource instance</returns>
    private ValueTask<object> Acquire(
        NoRequirements requirements,
        Deadline deadline,
        CancellationToken token
    )
    {
        Observed.Add(deadline);
        clock.Advance(TimeSpan.FromSeconds(1));
        return new ValueTask<object>(Acquired);
    }

    /// <summary>Controlled noncancelable release of the acquired instance</summary>
    /// <param name="resource">Resource supplied to release</param>
    /// <param name="deadline">Original execution deadline</param>
    /// <returns>Completion after the release gate</returns>
    private async ValueTask Release(object resource, Deadline deadline)
    {
        Releases++;
        Released = resource;
        Observed.Add(deadline);
        ReleaseEntered.SetResult();
        await ReleaseGate.Task.ConfigureAwait(false);
    }

    /// <summary>Resource use blocked until execution cancellation</summary>
    /// <param name="requirements">Empty execution requirements</param>
    /// <param name="deadline">Execution deadline</param>
    /// <param name="token">Execution cancellation notification</param>
    /// <returns>Unreachable success after the cancellable wait</returns>
    private async ValueTask<int> Use(
        NoRequirements requirements,
        Deadline deadline,
        CancellationToken token
    )
    {
        Observed.Add(deadline);
        clock.Advance(TimeSpan.FromSeconds(1));
        UseEntered.SetResult();
        await new TaskCompletionSource().Task.WaitAsync(token).ConfigureAwait(false);
        return 1;
    }
}
