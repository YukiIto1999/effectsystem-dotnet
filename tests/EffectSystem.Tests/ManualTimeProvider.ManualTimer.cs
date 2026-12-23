namespace EffectSystem.Tests;

/// <summary>Independent monotonic and wall clock movement with synchronous timer delivery</summary>
internal sealed partial class ManualTimeProvider
{
    /// <summary>Recorded timer delivery with awaited lifecycle completion</summary>
    /// <param name="clock">Clock supplying callback eligibility</param>
    /// <param name="callback">Runtime wakeup callback</param>
    /// <param name="state">Callback state supplied at creation</param>
    internal sealed class ManualTimer(
        ManualTimeProvider clock,
        TimerCallback callback,
        object? state
    ) : ITimer
    {
        /// <summary>Schedule state synchronization</summary>
        private readonly object gate = new();

        /// <summary>Next eligible monotonic timestamp</summary>
        private long? next;

        /// <summary>Requested recurring interval</summary>
        private TimeSpan period;

        /// <summary>Outstanding timer callback completion</summary>
        private TaskCompletionSource? delivery;

        /// <summary>Disposal state</summary>
        /// <value>Absence of future callback delivery</value>
        internal bool IsDisposed { get; private set; }

        /// <summary>Requested timer changes including initial creation</summary>
        /// <value>Due time and period pairs in request order</value>
        internal List<(TimeSpan DueTime, TimeSpan Period)> Schedules { get; } = [];

        /// <summary>Controlled rearming exception</summary>
        /// <value>Original exception from timer change</value>
        internal Exception? ChangeFailure { get; set; }

        /// <summary>Controlled rearming rejection</summary>
        /// <value>False result from timer change</value>
        internal bool RejectChange { get; set; }

        /// <summary>Controlled timer change barrier</summary>
        /// <value>Optional action before changing the timer schedule</value>
        internal Action? BeforeChange { get; set; }

        /// <summary>Controlled asynchronous disposal exception</summary>
        /// <value>Original exception after pending disposal work</value>
        internal Exception? DisposeFailure { get; set; }

        /// <summary>Explicit asynchronous disposal gate</summary>
        /// <value>Completion prerequisite for asynchronous disposal</value>
        internal Task DisposeCompletion { get; set; } = Task.CompletedTask;

        /// <summary>Asynchronous disposal entry barrier</summary>
        /// <value>Signal before pending disposal work</value>
        internal TaskCompletionSource DisposeStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <inheritdoc />
        /// <exception cref="Exception">Configured original timer rearming failure</exception>
        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            BeforeChange?.Invoke();
            lock (gate)
            {
                if (ChangeFailure is { } failure)
                    throw failure;
                if (IsDisposed || RejectChange)
                    return false;
                Schedules.Add((dueTime, period));
                this.period = period;
                next =
                    dueTime == Timeout.InfiniteTimeSpan
                        ? null
                        : clock.GetTimestamp() + dueTime.Ticks;
                return true;
            }
        }

        /// <summary>Delivery only after the scheduled monotonic timestamp</summary>
        internal void FireIfDue()
        {
            lock (gate)
            {
                if (IsDisposed || next is null || next > clock.GetTimestamp())
                    return;
            }
            FireEarly();
        }

        /// <summary>Explicit wakeup independent of monotonic clock eligibility</summary>
        internal void FireEarly()
        {
            TaskCompletionSource current;
            lock (gate)
            {
                if (IsDisposed)
                    return;
                next = period > TimeSpan.Zero ? clock.GetTimestamp() + period.Ticks : null;
                current = new(TaskCreationOptions.RunContinuationsAsynchronously);
                delivery = current;
            }
            try
            {
                callback(state);
            }
            finally
            {
                current.SetResult();
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            lock (gate)
            {
                IsDisposed = true;
                next = null;
            }
        }

        /// <inheritdoc />
        /// <exception cref="Exception">Configured original timer disposal failure</exception>
        public async ValueTask DisposeAsync()
        {
            Task pending;
            lock (gate)
            {
                IsDisposed = true;
                next = null;
                pending = delivery?.Task ?? Task.CompletedTask;
            }
            DisposeStarted.TrySetResult();
            await pending.ConfigureAwait(false);
            await DisposeCompletion.ConfigureAwait(false);
            if (DisposeFailure is { } failure)
                throw failure;
        }
    }
}
