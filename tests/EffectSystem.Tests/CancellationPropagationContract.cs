using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>効果の鎖を上る取り消しの割り当てと、合成子を通った取り消し例外の同一性</summary>
public sealed class CancellationPropagationContract
{
    /// <summary>割り当てを比べる浅い鎖の深さ</summary>
    private const int ShallowDepth = 250;

    /// <summary>浅い鎖の 4 倍の深さ</summary>
    private const int DeepDepth = ShallowDepth * 4;

    /// <summary>鎖を同期に組んで上る測定の thread の stack の大きさ</summary>
    private const int StackSize = 256 * 1024 * 1024;

    /// <summary>末端の取り消しを親の取り消しへ帰属させる Bind の鎖の、深さに線形な割り当て</summary>
    /// <remarks>段ごとの例外の投げ直しは段ごとに伸びる stack trace を写し、深さを 4 倍にした割り当てを 16 倍へ近づける</remarks>
    [Test]
    public async Task Canceling_the_end_of_a_bind_chain_allocates_linearly_in_its_depth()
    {
        var shallow = await Measure(ShallowDepth);
        var deep = await Measure(DeepDepth);

        await Assert.That(shallow.Exit is EffectExit<string, int>.Canceled).IsTrue();
        await Assert.That(deep.Exit is EffectExit<string, int>.Canceled).IsTrue();
        await Assert.That(deep.Allocated).IsLessThan(shallow.Allocated * 6);
    }

    /// <summary>親の取り消しの後に始まらない Bind の継続と、確定しない成功</summary>
    [Test]
    public async Task A_bind_continuation_does_not_start_after_the_parent_cancels()
    {
        using var parent = new CancellationTokenSource();
        var fx = new EffectContext<NoRequirements, string>();
        var effect = fx.Try(
                (_, _, _) =>
                {
                    parent.Cancel();
                    return ValueTask.FromResult(1);
                },
                exception => exception.Message
            )
            .Bind(value => fx.Succeed(value + 1));

        var exit = await EffectTestExecution.Run(effect, NoRequirements.Shared, parent.Token);

        await Assert.That(exit is EffectExit<string, int>.Canceled).IsTrue();
    }

    /// <summary>鎖の内側で送出された親の取り消しの、新しく作った取り消しと等しい終了</summary>
    [Test]
    public async Task A_parent_cancellation_thrown_inside_a_chain_equals_a_fresh_canceled_exit()
    {
        using var parent = new CancellationTokenSource();
        var fx = new EffectContext<NoRequirements, string>();
        var effect = fx.Succeed(1)
            .Bind(_ =>
                fx.Try<int>(
                    (_, _, _) =>
                    {
                        parent.Cancel();
                        throw new OperationCanceledException(parent.Token);
                    },
                    exception => exception.Message
                )
            );

        var exit = await EffectTestExecution.Run(effect, NoRequirements.Shared, parent.Token);

        await Assert.That(exit).IsEqualTo(new EffectExit<string, int>.Canceled());
    }

    /// <summary>合成子を通った帰属先のない取り消し例外の、元のインスタンスを持つ欠陥</summary>
    /// <param name="combinator">取り消しで終える効果を包む合成子の番号</param>
    [Test]
    [Arguments(0)]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    [Arguments(4)]
    [Arguments(5)]
    [Arguments(6)]
    [Arguments(7)]
    [Arguments(8)]
    [Arguments(9)]
    [Arguments(10)]
    public async Task A_thrown_cancellation_keeps_its_instance_through_each_combinator(
        int combinator
    )
    {
        var cancellation = new OperationCanceledException();
        var fx = new EffectContext<NoRequirements, string>();
        var canceled = fx.Try<int>((_, _, _) => throw cancellation, _ => "failed");
        var effect = combinator switch
        {
            0 => fx.Succeed(1).Bind(_ => canceled),
            1 => canceled.Bind(value => fx.Succeed(value)),
            2 => canceled.Map(value => value + 1),
            3 => canceled.MapFailure(failure => failure + "!"),
            4 => canceled.Recover(failure => fx.Fail<int>(failure)),
            5 => fx.Traverse([1], _ => canceled).Map(values => values.Count),
            6 => fx.TraverseConcurrent([1], 1, _ => canceled).Map(values => values.Count),
            7 => fx.AcquireRelease(canceled, (_, _) => ValueTask.CompletedTask, fx.Succeed),
            8 => fx.AcquireRelease(fx.Succeed(1), (_, _) => ValueTask.CompletedTask, _ => canceled),
            9 => fx.Access(_ => canceled),
            _ => canceled.Zip(fx.Succeed(2)).Map(pair => pair.First),
        };

        var exit = await EffectTestExecution.Run(
            effect,
            NoRequirements.Shared,
            CancellationToken.None
        );

        await Assert
            .That(
                exit
                    is EffectExit<string, int>.Defected
                    {
                        Exception: UnattributedCancellationException
                        {
                            InnerException: var original
                        },
                    }
                    && ReferenceEquals(original, cancellation)
            )
            .IsTrue();
    }

    /// <summary>深さ <paramref name="depth"/> の鎖の取り消しが、実行を始めた thread で同期に割り当てた量</summary>
    /// <remarks>鎖の各段は同期に完了し、取り消しは実行の呼び出しから戻る前に鎖を上り終える</remarks>
    /// <param name="depth">鎖の Bind の段数</param>
    /// <returns>測定した割り当てと runtime が分類した終了</returns>
    private static async Task<(long Allocated, EffectExit<string, int> Exit)> Measure(int depth)
    {
        using var warmUp = new CancellationTokenSource();
        using var parent = new CancellationTokenSource();
        var measured = new TaskCompletionSource<(long, Task<EffectExit<string, int>>, Task)>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var thread = new Thread(
            () =>
            {
                // 型の読み込みと JIT の割り当てを測定から外す同じ深さの一回
                var first = Cancel(warmUp, depth).AsTask();
                var before = GC.GetAllocatedBytesForCurrentThread();
                var run = Cancel(parent, depth);
                var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                measured.SetResult((allocated, run.AsTask(), first));
            },
            StackSize
        );
        thread.Start();
        var (allocated, run, first) = await measured.Task;
        await first;
        return (allocated, await run);
    }

    /// <summary>末端で親を取り消して取り消し例外を送出する、深さ <paramref name="depth"/> の Bind の鎖の実行</summary>
    /// <param name="parent">末端が取り消す親の取り消し元</param>
    /// <param name="depth">鎖の Bind の段数</param>
    /// <returns>runtime が分類する終了</returns>
    private static ValueTask<EffectExit<string, int>> Cancel(
        CancellationTokenSource parent,
        int depth
    ) =>
        EffectTestExecution.Run(
            Step(new EffectContext<NoRequirements, string>(), parent, 0, depth),
            NoRequirements.Shared,
            parent.Token
        );

    /// <summary>位置 <paramref name="index"/> から末端までの同期に完了する段の鎖</summary>
    /// <param name="fx">段を作る文脈</param>
    /// <param name="parent">末端が取り消す親の取り消し元</param>
    /// <param name="index">この段の位置</param>
    /// <param name="depth">末端の位置</param>
    /// <returns>末端まで次の段を Bind で繋ぐ効果</returns>
    private static Effect<NoRequirements, string, int> Step(
        EffectContext<NoRequirements, string> fx,
        CancellationTokenSource parent,
        int index,
        int depth
    ) =>
        fx.Try(
                (_, _, _) =>
                {
                    if (index < depth)
                        return ValueTask.FromResult(index);
                    parent.Cancel();
                    throw new OperationCanceledException(parent.Token);
                },
                exception => exception.Message
            )
            .Bind(next => Step(fx, parent, next + 1, depth));
}
