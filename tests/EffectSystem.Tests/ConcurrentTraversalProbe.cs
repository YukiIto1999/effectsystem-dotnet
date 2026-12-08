using EffectSystem.Domain;

namespace EffectSystem.Tests;

/// <summary>Children of a concurrent traversal that the test releases one by one</summary>
internal sealed class ConcurrentTraversalProbe
{
    /// <summary>Running count synchronization</summary>
    private readonly object gate = new();

    /// <summary>Number of children currently between start and finish</summary>
    private int running;

    /// <summary>Children for a traversal of the given number of items</summary>
    /// <param name="count">Number of items</param>
    internal ConcurrentTraversalProbe(int count)
    {
        Arrivals = Signals(count);
        Releases = Signals(count);
        Cancellations = Signals(count);
    }

    /// <summary>Signal per child after it started running</summary>
    internal TaskCompletionSource[] Arrivals { get; }

    /// <summary>Gate per child that lets it succeed</summary>
    internal TaskCompletionSource[] Releases { get; }

    /// <summary>Signal per child after it observed cancellation</summary>
    internal TaskCompletionSource[] Cancellations { get; }

    /// <summary>Start order of the children</summary>
    internal List<int> Started { get; } = [];

    /// <summary>Callback registrations kept until the traversal disposes the token source</summary>
    private readonly List<CancellationTokenRegistration> registrations = [];

    /// <summary>Largest number of children running at once</summary>
    internal int Peak { get; private set; }

    /// <summary>Number of children currently running</summary>
    internal int Running
    {
        get
        {
            lock (gate)
                return running;
        }
    }

    /// <summary>Child that succeeds with the value once released and ends canceled when the token is canceled first</summary>
    /// <param name="index">Position of the child</param>
    /// <param name="value">Success value</param>
    /// <param name="cleanup">Completion the child waits for after it observed cancellation and before it ends</param>
    /// <param name="callbackFailure">Exception that a callback the child registers on its token throws</param>
    /// <param name="whenCanceled">Exit the child returns instead of ending canceled</param>
    /// <returns>Description of the child</returns>
    internal Effect<NoRequirements, string, int> Gated(
        int index,
        int value,
        Task? cleanup = null,
        Exception? callbackFailure = null,
        EffectExit<string, int>? whenCanceled = null
    ) =>
        new(
            async (_, _, token) =>
            {
                Enter(index);
                if (callbackFailure is not null)
                    Hold(token.Register(() => throw callbackFailure));
                try
                {
                    Arrivals[index].SetResult();
                    await Releases[index].Task.WaitAsync(token).ConfigureAwait(false);
                    return new EffectExit<string, int>.Succeeded(value);
                }
                catch (OperationCanceledException)
                {
                    Cancellations[index].SetResult();
                    if (cleanup is not null)
                        await cleanup.ConfigureAwait(false);
                    if (whenCanceled is not null)
                        return whenCanceled;
                    throw;
                }
                finally
                {
                    Leave();
                }
            }
        );

    /// <summary>Child that starts, waits for another child to start, and then ends with the exit</summary>
    /// <param name="index">Position of the child</param>
    /// <param name="after">Child whose start the child waits for</param>
    /// <param name="exit">Exit the child returns</param>
    /// <returns>Description of the child</returns>
    internal Effect<NoRequirements, string, int> EndsAfter(
        int index,
        int after,
        EffectExit<string, int> exit
    ) => After(index, after, () => exit);

    /// <summary>Child that starts, waits for another child to start, and then throws the exception</summary>
    /// <param name="index">Position of the child</param>
    /// <param name="after">Child whose start the child waits for</param>
    /// <param name="exception">Exception the child throws</param>
    /// <returns>Description of the child</returns>
    internal Effect<NoRequirements, string, int> ThrowsAfter(
        int index,
        int after,
        Exception exception
    ) => After(index, after, () => throw exception);

    /// <summary>Run of a traversal over one item per child of this probe</summary>
    /// <param name="limit">Largest number of children running at once</param>
    /// <param name="child">Child for each position</param>
    /// <param name="cancellationToken">Caller cancellation</param>
    /// <returns>Runtime classified exit</returns>
    internal Task<EffectExit<string, IReadOnlyList<int>>> Start(
        int limit,
        Func<int, Effect<NoRequirements, string, int>> child,
        CancellationToken cancellationToken = default
    ) =>
        EffectTestExecution
            .Run(
                new EffectContext<NoRequirements, string>().TraverseConcurrent(
                    Enumerable.Range(0, Arrivals.Length),
                    limit,
                    child
                ),
                NoRequirements.Shared,
                cancellationToken
            )
            .AsTask();

    /// <summary>Child that starts, waits for another child to start, and then ends</summary>
    /// <param name="index">Position of the child</param>
    /// <param name="after">Child whose start the child waits for</param>
    /// <param name="end">Exit the child returns, or the exception it throws</param>
    /// <returns>Description of the child</returns>
    private Effect<NoRequirements, string, int> After(
        int index,
        int after,
        Func<EffectExit<string, int>> end
    ) =>
        new(
            async (_, _, _) =>
            {
                Enter(index);
                try
                {
                    Arrivals[index].SetResult();
                    await Arrivals[after].Task.ConfigureAwait(false);
                    return end();
                }
                finally
                {
                    Leave();
                }
            }
        );

    /// <summary>Asynchronous signals that never run continuations inline</summary>
    /// <param name="count">Number of signals</param>
    /// <returns>One signal per child</returns>
    private static TaskCompletionSource[] Signals(int count) =>
        [
            .. Enumerable
                .Range(0, count)
                .Select(_ => new TaskCompletionSource(
                    TaskCreationOptions.RunContinuationsAsynchronously
                )),
        ];

    /// <summary>Registration kept so that the child ending first cannot remove the callback before it runs</summary>
    /// <param name="registration">Callback registration on the child token</param>
    private void Hold(CancellationTokenRegistration registration)
    {
        lock (gate)
            registrations.Add(registration);
    }

    /// <summary>Start of a child</summary>
    /// <param name="index">Position of the child</param>
    private void Enter(int index)
    {
        lock (gate)
        {
            Started.Add(index);
            running++;
            Peak = Math.Max(Peak, running);
        }
    }

    /// <summary>Finish of a child</summary>
    private void Leave()
    {
        lock (gate)
            running--;
    }
}
