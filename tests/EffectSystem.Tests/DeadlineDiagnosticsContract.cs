using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>Completed outcome preservation when overrun diagnostics fail</summary>
public sealed class DeadlineDiagnosticsContract
{
    /// <summary>Original outcome and sink exception retained in a dedicated defect</summary>
    /// <param name="outcome">Succeeded failed or defected outcome selector</param>
    /// <param name="throwCancellation">Cancellation exception from the sink</param>
    [Test]
    [Arguments(0, false)]
    [Arguments(1, false)]
    [Arguments(2, false)]
    [Arguments(0, true)]
    [Arguments(1, true)]
    [Arguments(2, true)]
    public async Task A_throwing_sink_preserves_the_completed_exit_and_original_exception(
        int outcome,
        bool throwCancellation
    )
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
        var completed = DeadlineOwnerFaultAssertions.TerminalExit(outcome);
        Exception sinkFailure = throwCancellation
            ? new OperationCanceledException()
            : new InvalidOperationException();
        var diagnostics = new ThrowingDiagnostics(sinkFailure);
        Effect<NoRequirements, string, int> effect = new(
            (_, _, _) =>
            {
                clock.Advance(TimeSpan.FromSeconds(3));
                return new ValueTask<EffectExit<string, int>>(completed);
            }
        );
        var callbacks = 0;
        var exit = await new EffectRuntime<NoRequirements>(
            NoRequirements.Shared,
            clock,
            diagnostics
        ).Run(
            effect,
            deadline,
            _ =>
            {
                callbacks++;
                return "expired";
            },
            CancellationToken.None
        );

        await Assert
            .That(
                exit
                    is EffectExit<string, int>.Defected
                    {
                        Exception: DeadlineDiagnosticsException<string, int>
                        {
                            CompletedExit: var original,
                            InnerException: var inner,
                        },
                    }
                    && ReferenceEquals(original, completed)
                    && ReferenceEquals(inner, sinkFailure)
            )
            .IsTrue();
        await Assert
            .That(diagnostics.Overruns.Single())
            .IsEqualTo((deadline, TimeSpan.FromSeconds(2)));
        await Assert.That(callbacks).IsEqualTo(0);
    }

    /// <summary>Original terminal outcome retained when completion clock observation fails</summary>
    /// <param name="outcome">Succeeded failed or defected outcome selector</param>
    /// <param name="throwCancellation">Cancellation exception from the completion clock</param>
    /// <returns>Completion of completion clock fault assertions</returns>
    [Test]
    [Arguments(0, false)]
    [Arguments(1, false)]
    [Arguments(2, false)]
    [Arguments(0, true)]
    [Arguments(1, true)]
    [Arguments(2, true)]
    public async Task A_throwing_completion_clock_preserves_the_completed_exit(
        int outcome,
        bool throwCancellation
    )
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
        var completed = DeadlineOwnerFaultAssertions.TerminalExit(outcome);
        Exception failure = throwCancellation
            ? new OperationCanceledException()
            : new InvalidOperationException("completion clock");
        var diagnostics = new RecordingDeadlineDiagnostics();
        Effect<NoRequirements, string, int> effect = new(
            (_, _, _) =>
            {
                clock.ClockFailure = failure;
                return new ValueTask<EffectExit<string, int>>(completed);
            }
        );
        var mapped = 0;
        var exit = await new EffectRuntime<NoRequirements>(
            NoRequirements.Shared,
            clock,
            diagnostics
        ).Run(
            effect,
            deadline,
            _ =>
            {
                mapped++;
                return "expired";
            },
            CancellationToken.None
        );

        await Assert
            .That(
                exit
                    is EffectExit<string, int>.Defected
                    {
                        Exception: DeadlineDiagnosticsException<string, int>
                        {
                            CompletedExit: var original,
                            InnerException: var inner,
                        },
                    }
                    && ReferenceEquals(original, completed)
                    && ReferenceEquals(inner, failure)
            )
            .IsTrue();
        await Assert.That(mapped).IsEqualTo(0);
        await Assert.That(diagnostics.Overruns.Count).IsEqualTo(0);
        await Assert.That(clock.Timers.Single().IsDisposed).IsTrue();
    }

    /// <summary>Recording sink with a controlled failure after observation</summary>
    /// <param name="failure">Original exception thrown by the sink</param>
    private sealed class ThrowingDiagnostics(Exception failure) : IDeadlineDiagnostics
    {
        /// <summary>Overrun observations preceding the sink failure</summary>
        /// <value>Invocation ordered deadline and overrun pairs</value>
        internal List<(Deadline Deadline, TimeSpan Overrun)> Overruns { get; } = [];

        /// <summary>Observation retention before failure propagation</summary>
        /// <param name="deadline">Original execution deadline</param>
        /// <param name="overrun">Measured positive completion lateness</param>
        /// <exception cref="Exception">Configured original sink failure</exception>
        public void RecordOverrun(Deadline deadline, TimeSpan overrun)
        {
            Overruns.Add((deadline, overrun));
            throw failure;
        }
    }
}
