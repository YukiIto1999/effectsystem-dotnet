using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>並行の走査の、失敗と欠陥による組の終了と、兄弟の取り消しと合流の契約</summary>
public sealed class ConcurrentTraversalFailureContract
{
    /// <summary>最初の失敗が、走っている兄弟を取り消し、その終了を待ってから失敗を返し、まだ始めていない子を始めないこと</summary>
    [Test]
    public async Task The_first_failure_cancels_the_running_sibling_waits_for_it_and_starts_no_other_child()
    {
        var probe = new ConcurrentTraversalProbe(4);
        var cleanup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var run = probe.Start(
            2,
            index =>
                index switch
                {
                    0 => probe.Gated(0, 0, cleanup.Task),
                    1 => probe.EndsAfter(1, 0, new EffectExit<string, int>.Failed("wrong")),
                    _ => probe.Gated(index, index),
                }
        );

        await ExecutionBarrier.WaitFor(probe.Cancellations[0].Task, run);
        var returnedBeforeCleanup = run.IsCompleted;
        cleanup.SetResult();
        var exit = await run;

        await Assert.That(returnedBeforeCleanup).IsFalse();
        await Assert
            .That(exit is EffectExit<string, IReadOnlyList<int>>.Failed { Failure: "wrong" })
            .IsTrue();
        await Assert.That(probe.Started.Order().SequenceEqual([0, 1])).IsTrue();
        await Assert.That(probe.Running).IsEqualTo(0);
    }

    /// <summary>取り消された兄弟の欠陥は、兄弟を取り消した失敗より優先し、同じ例外のまま返ること</summary>
    [Test]
    public async Task A_defect_of_a_canceled_sibling_wins_over_the_failure_that_canceled_it()
    {
        var probe = new ConcurrentTraversalProbe(2);
        var defect = new InvalidOperationException("cleanup");
        var run = probe.Start(
            2,
            index =>
                index == 0
                    ? probe.Gated(0, 0, whenCanceled: new EffectExit<string, int>.Defected(defect))
                    : probe.EndsAfter(1, 0, new EffectExit<string, int>.Failed("wrong"))
        );

        var exit = await run;

        await Assert
            .That(
                exit is EffectExit<string, IReadOnlyList<int>>.Defected { Exception: var thrown }
                    && ReferenceEquals(thrown, defect)
            )
            .IsTrue();
    }

    /// <summary>複数の欠陥は、終えた順でなく入力順の <see cref="AggregateException"/> にまとめて返ること</summary>
    [Test]
    public async Task Several_defects_are_returned_together_in_input_order()
    {
        var probe = new ConcurrentTraversalProbe(2);
        var later = new InvalidOperationException("later");
        var earlier = new InvalidOperationException("earlier");
        var run = probe.Start(
            2,
            index =>
                index == 0
                    ? probe.Gated(0, 0, whenCanceled: new EffectExit<string, int>.Defected(later))
                    : probe.EndsAfter(1, 0, new EffectExit<string, int>.Defected(earlier))
        );

        var exit = await run;

        await Assert
            .That(
                exit
                    is EffectExit<string, IReadOnlyList<int>>.Defected
                    {
                        Exception: AggregateException { InnerExceptions: [var first, var second] },
                    }
                    && ReferenceEquals(first, later)
                    && ReferenceEquals(second, earlier)
            )
            .IsTrue();
    }

    /// <summary>子を作る関数か子が送出した例外は、兄弟を取り消す走査の欠陥になること</summary>
    [Test]
    public async Task An_exception_thrown_for_a_child_is_a_defect_that_cancels_the_siblings()
    {
        var probe = new ConcurrentTraversalProbe(2);
        var thrown = new InvalidOperationException("body");
        var run = probe.Start(
            2,
            index => index == 0 ? probe.Gated(0, 0) : probe.ThrowsAfter(1, 0, thrown)
        );

        var exit = await run;

        await Assert
            .That(
                exit is EffectExit<string, IReadOnlyList<int>>.Defected { Exception: var defect }
                    && ReferenceEquals(defect, thrown)
            )
            .IsTrue();
        await Assert.That(probe.Cancellations[0].Task.IsCompleted).IsTrue();
    }
}
