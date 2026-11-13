using EffectSystem.Domain;

namespace EffectSystem.Tests;

/// <summary>Deterministic execution for contracts unrelated to elapsed time</summary>
internal static class EffectTestExecution
{
    /// <summary>Unexpired deadline for the fixed test clock</summary>
    /// <value>One hour after the test clock origin</value>
    internal static Deadline Deadline => new(ManualTimeProvider.Origin.AddHours(1));

    /// <summary>Execution with an isolated clock and recorded overruns</summary>
    /// <typeparam name="TRequirements">Requirements supplied to the effect</typeparam>
    /// <typeparam name="TFailure">Expected failure type</typeparam>
    /// <typeparam name="TValue">Success value type</typeparam>
    /// <param name="effect">Description under test</param>
    /// <param name="requirements">Capabilities available during execution</param>
    /// <param name="cancellationToken">Parent cancellation notification</param>
    /// <returns>Runtime classified exit</returns>
    internal static ValueTask<EffectExit<TFailure, TValue>> Run<TRequirements, TFailure, TValue>(
        Effect<TRequirements, TFailure, TValue> effect,
        TRequirements requirements,
        CancellationToken cancellationToken
    )
        where TRequirements : IEffectRequirements =>
        new EffectRuntime<TRequirements>(
            requirements,
            new ManualTimeProvider(),
            new RecordingDeadlineDiagnostics()
        ).Run(effect, Deadline, _ => throw new InvalidOperationException(), cancellationToken);
}
