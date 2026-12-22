using EffectSystem.Domain;

namespace EffectSystem.Tests;

/// <summary>Deterministic execution for contracts unrelated to elapsed time</summary>
internal static class EffectTestExecution
{
    /// <summary>Unexpired deadline for direct <c>Effect.Run</c> calls, where no runtime reads a clock</summary>
    /// <value>One hour budget from the monotonic origin of a fresh test clock</value>
    internal static Deadline Deadline =>
        Deadline.FromBudget(new ManualTimeProvider(), TimeSpan.FromHours(1));

    /// <summary>Execution with an isolated clock, an unexpired one hour deadline on that clock, and recorded overruns</summary>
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
        where TRequirements : IEffectRequirements
    {
        var clock = new ManualTimeProvider();
        return new EffectRuntime<TRequirements>(
            requirements,
            clock,
            new RecordingDeadlineDiagnostics()
        ).Run(
            effect,
            Deadline.FromBudget(clock, TimeSpan.FromHours(1)),
            _ => throw new InvalidOperationException(),
            cancellationToken
        );
    }
}
