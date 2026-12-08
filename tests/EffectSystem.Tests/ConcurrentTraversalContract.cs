using CsCheck;
using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>同時に走らせる数を限った並行の走査の、上限、開始と成功値の順序、構築、入力の境界の契約</summary>
public sealed class ConcurrentTraversalContract
{
    /// <summary>子を作る文脈</summary>
    private static EffectContext<NoRequirements, string> Fx => new();

    /// <summary>構築では要素を列挙せず子も作らず、実行ごとに一度だけ列挙すること</summary>
    [Test]
    public async Task TraverseConcurrent_enumerates_the_items_once_per_run_and_not_when_built()
    {
        var enumerations = 0;
        var built = 0;
        IEnumerable<int> Items()
        {
            enumerations++;
            yield return 1;
            yield return 2;
        }
        var effect = Fx.TraverseConcurrent(
            Items(),
            2,
            value =>
            {
                Interlocked.Increment(ref built);
                return Fx.Succeed(value * 10);
            }
        );
        var enumeratedWhenBuilt = enumerations;
        var builtWhenBuilt = built;

        var first = await Run(effect);
        var second = await Run(effect);

        await Assert.That(enumeratedWhenBuilt).IsEqualTo(0);
        await Assert.That(builtWhenBuilt).IsEqualTo(0);
        await Assert.That(enumerations).IsEqualTo(2);
        await Assert.That(built).IsEqualTo(4);
        await Assert
            .That(first is EffectExit<string, IReadOnlyList<int>>.Succeeded { Value: [10, 20] })
            .IsTrue();
        await Assert
            .That(second is EffectExit<string, IReadOnlyList<int>>.Succeeded { Value: [10, 20] })
            .IsTrue();
    }

    /// <summary>同時に走る子が上限を超えず、空いた分だけ入力順に始まり、成功値が完了順でなく入力順に並ぶこと</summary>
    /// <remarks>要素の数、上限、子を終わらせる順を生成し、子を一つ終わらせるたびに走っている数を観測する</remarks>
    [Test]
    public async Task TraverseConcurrent_runs_up_to_the_limit_in_input_order_and_returns_values_in_input_order()
    {
        var cases = Gen.Select(Gen.Int[0, 8], Gen.Int[1, 5])
            .SelectMany(sizes =>
                Gen.Int[0, 7].Array[sizes.Item1].Select(order => (sizes.Item1, sizes.Item2, order))
            );

        await cases.SampleAsync(sample => Holds(sample.Item1, sample.Item2, sample.order));
    }

    /// <summary>要素が無ければ、子を作らず空の成功値で終えること</summary>
    [Test]
    public async Task TraverseConcurrent_with_no_items_succeeds_with_no_values_and_builds_no_child()
    {
        var built = 0;
        var effect = Fx.TraverseConcurrent(
            Array.Empty<int>(),
            3,
            value =>
            {
                built++;
                return Fx.Succeed(value);
            }
        );

        var exit = await Run(effect);

        await Assert
            .That(exit is EffectExit<string, IReadOnlyList<int>>.Succeeded { Value.Count: 0 })
            .IsTrue();
        await Assert.That(built).IsEqualTo(0);
    }

    /// <summary>1 未満の上限は、要素を列挙せず子も作らずに構築の時点で拒むこと</summary>
    /// <param name="limit">1 未満の上限</param>
    [Test]
    [Arguments(0)]
    [Arguments(-1)]
    [Arguments(int.MinValue)]
    public async Task TraverseConcurrent_rejects_a_limit_below_one_when_built(int limit)
    {
        var enumerated = false;
        var built = false;
        IEnumerable<int> Items()
        {
            enumerated = true;
            yield return 1;
        }

        var rejected = await Assert
            .That(() =>
                Fx.TraverseConcurrent(
                    Items(),
                    limit,
                    value =>
                    {
                        built = true;
                        return Fx.Succeed(value);
                    }
                )
            )
            .ThrowsExactly<ArgumentOutOfRangeException>();

        await Assert.That(rejected?.ParamName).IsEqualTo("maxConcurrency");
        await Assert.That(enumerated).IsFalse();
        await Assert.That(built).IsFalse();
    }

    /// <summary>子を一つずつ終わらせる走査の観測</summary>
    /// <param name="count">要素の数</param>
    /// <param name="limit">同時に走らせる子の数の上限</param>
    /// <param name="order">走っている子のどれを次に終わらせるかの選択</param>
    /// <returns>全ての観測点で契約が成り立てば true</returns>
    private static async Task<bool> Holds(int count, int limit, int[] order)
    {
        var probe = new ConcurrentTraversalProbe(count);
        var run = Run(
                Fx.TraverseConcurrent(
                    Enumerable.Range(0, count),
                    limit,
                    index => probe.Gated(index, Value(index))
                )
            )
            .AsTask();
        var running = new List<int>();
        var next = 0;
        for (; next < Math.Min(limit, count); next++)
        {
            await ExecutionBarrier.WaitFor(probe.Arrivals[next].Task, run);
            running.Add(next);
        }

        var filled = probe.Running == running.Count;
        foreach (var choice in order)
        {
            var finished = running[choice % running.Count];
            running.Remove(finished);
            probe.Releases[finished].SetResult();
            if (next < count)
            {
                await ExecutionBarrier.WaitFor(probe.Arrivals[next].Task, run);
                running.Add(next);
                next++;
                filled &= probe.Running == running.Count;
            }
        }

        var exit = await run;
        return filled
            && probe.Peak == Math.Min(limit, count)
            && probe.Started.SequenceEqual(Enumerable.Range(0, count))
            && exit is EffectExit<string, IReadOnlyList<int>>.Succeeded { Value: var values }
            && values.SequenceEqual(Enumerable.Range(0, count).Select(Value));
    }

    /// <summary>子の位置と異なる成功値</summary>
    /// <param name="index">子の位置</param>
    /// <returns>子が返す成功値</returns>
    private static int Value(int index) => (index * 7) + 3;

    /// <summary>取り消しの無い実行</summary>
    /// <param name="effect">実行する走査</param>
    /// <returns>runtime が分類した終了</returns>
    private static ValueTask<EffectExit<string, IReadOnlyList<int>>> Run(
        Effect<NoRequirements, string, IReadOnlyList<int>> effect
    ) => EffectTestExecution.Run(effect, NoRequirements.Shared, CancellationToken.None);
}
