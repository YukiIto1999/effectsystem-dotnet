namespace EffectSystem.Tests;

/// <summary>Timestamps at an arbitrary frequency that the test sets directly, including backward steps</summary>
/// <param name="frequency">Timestamps per second reported as <see cref="TimeProvider.TimestampFrequency" /></param>
/// <param name="timestamp">Initially observed timestamp</param>
internal sealed class ScriptedTimestampProvider(long frequency, long timestamp) : TimeProvider
{
    /// <summary>Currently observed timestamp</summary>
    /// <value>Raw timestamp in units of the configured frequency</value>
    internal long Timestamp { get; set; } = timestamp;

    /// <inheritdoc />
    public override long TimestampFrequency => frequency;

    /// <inheritdoc />
    public override long GetTimestamp() => Timestamp;
}
