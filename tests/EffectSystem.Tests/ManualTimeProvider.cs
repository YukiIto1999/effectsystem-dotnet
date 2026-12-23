namespace EffectSystem.Tests;

/// <summary>Independent monotonic and wall clock movement with synchronous timer delivery</summary>
internal sealed partial class ManualTimeProvider : TimeProvider
{
    /// <summary>Initial UTC instant shared by isolated clock instances</summary>
    internal static readonly DateTimeOffset Origin = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Clock state synchronization</summary>
    private readonly object gate = new();

    /// <summary>Currently observed wall clock instant</summary>
    private DateTimeOffset now = Origin;

    /// <summary>Currently observed monotonic timestamp in <see cref="TimeSpan" /> ticks</summary>
    private long timestamp;

    /// <summary>Timers created by the runtime under test</summary>
    /// <value>Creation ordered timer records</value>
    internal List<ManualTimer> Timers { get; } = [];

    /// <summary>Controlled monotonic clock observation failure</summary>
    /// <value>Original exception from the next monotonic clock observations</value>
    internal Exception? ClockFailure { get; set; }

    /// <summary>Controlled timer allocation failure</summary>
    /// <value>Original exception from timer creation</value>
    internal Exception? CreateFailure { get; set; }

    /// <summary>Controlled monotonic clock observation barrier</summary>
    /// <value>Optional action before reading the monotonic clock</value>
    internal Action? BeforeClockRead { get; set; }

    /// <inheritdoc />
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <inheritdoc />
    /// <exception cref="Exception">Configured original clock observation failure</exception>
    public override long GetTimestamp()
    {
        BeforeClockRead?.Invoke();
        if (ClockFailure is { } failure)
            throw failure;
        lock (gate)
            return timestamp;
    }

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow()
    {
        lock (gate)
            return now;
    }

    /// <summary>Wall clock adjustment that leaves the monotonic clock and timers untouched</summary>
    /// <param name="value">New UTC instant including backward movement</param>
    internal void SetUtcNow(DateTimeOffset value)
    {
        lock (gate)
            now = value;
    }

    /// <summary>Monotonic advancement without timer delivery or wall clock movement</summary>
    /// <param name="elapsed">Nonnegative amount of monotonic movement</param>
    internal void Elapse(TimeSpan elapsed)
    {
        var current = GetTimestamp();
        lock (gate)
            timestamp = current + elapsed.Ticks;
    }

    /// <summary>Monotonic advancement followed by due timer delivery</summary>
    /// <param name="elapsed">Nonnegative amount of monotonic movement</param>
    internal void Advance(TimeSpan elapsed)
    {
        Elapse(elapsed);
        foreach (var timer in Timers)
            timer.FireIfDue();
    }

    /// <inheritdoc />
    /// <exception cref="Exception">Configured original timer allocation failure</exception>
    public override ITimer CreateTimer(
        TimerCallback callback,
        object? state,
        TimeSpan dueTime,
        TimeSpan period
    )
    {
        if (CreateFailure is { } failure)
            throw failure;
        var timer = new ManualTimer(this, callback, state);
        timer.Change(dueTime, period);
        Timers.Add(timer);
        return timer;
    }
}
