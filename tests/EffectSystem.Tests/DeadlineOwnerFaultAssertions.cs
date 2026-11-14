using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;

namespace EffectSystem.Tests;

/// <summary>Owned teardown fault identity assertions</summary>
internal static class DeadlineOwnerFaultAssertions
{
    /// <summary>Completed exit identity retained alongside independent teardown faults</summary>
    /// <param name="exit">Observed runtime result</param>
    /// <param name="completed">Original completed exit instance</param>
    /// <param name="failures">Original independent teardown exceptions</param>
    /// <returns>Completion of identity assertions</returns>
    internal static async Task Preserves(
        EffectExit<string, int> exit,
        EffectExit<string, int> completed,
        params Exception[] failures
    )
    {
        await Assert
            .That(
                exit
                    is EffectExit<string, int>.Defected
                    {
                        Exception: ResourceReleaseException<string, int>
                        {
                            UseOutcome: ResourceUseOutcome<string, int>.Returned
                            {
                                Exit: var original
                            },
                        },
                    }
                    && ReferenceEquals(original, completed)
            )
            .IsTrue();
        var fault = ((EffectExit<string, int>.Defected)exit).Exception;
        var release = (ResourceReleaseException<string, int>)fault;
        var actual = Leaves(release.InnerException!);
        await Assert.That(actual.Length).IsEqualTo(failures.Length);
        foreach (var failure in failures)
            await Assert.That(actual.Count(item => ReferenceEquals(item, failure))).IsEqualTo(1);
    }

    /// <summary>Original leaf exceptions without framework cancellation aggregation</summary>
    /// <param name="failure">Owned exception or aggregate</param>
    /// <returns>Original independent exception instances</returns>
    internal static Exception[] Leaves(Exception failure) =>
        failure is AggregateException aggregate
            ? aggregate.Flatten().InnerExceptions.ToArray()
            : [failure];

    /// <summary>Independent original terminal outcome</summary>
    /// <param name="outcome">Succeeded failed or defected outcome selector</param>
    /// <returns>Original exit instance for reference identity assertions</returns>
    /// <exception cref="ArgumentOutOfRangeException">Unknown test outcome selector</exception>
    internal static EffectExit<string, int> TerminalExit(int outcome) =>
        outcome switch
        {
            0 => new EffectExit<string, int>.Succeeded(7),
            1 => new EffectExit<string, int>.Failed("business failure"),
            2 => new EffectExit<string, int>.Defected(new InvalidOperationException()),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome)),
        };
}
