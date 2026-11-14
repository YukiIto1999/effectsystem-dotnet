using System.Collections.Concurrent;
using EffectSystem.Domain;

namespace EffectSystem.Tests;

/// <summary>Observed completion overruns for an isolated execution</summary>
internal sealed class RecordingDeadlineDiagnostics : IDeadlineDiagnostics
{
    /// <summary>Recorded deadline and elapsed overrun pairs</summary>
    /// <value>Thread safe completion observations</value>
    internal ConcurrentQueue<(Deadline Deadline, TimeSpan Overrun)> Overruns { get; } = new();

    /// <inheritdoc />
    public void RecordOverrun(Deadline deadline, TimeSpan overrun) =>
        Overruns.Enqueue((deadline, overrun));
}
