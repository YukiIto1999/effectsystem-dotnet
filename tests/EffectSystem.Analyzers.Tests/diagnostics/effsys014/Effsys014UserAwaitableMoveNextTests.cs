using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>MoveNextAsync の戻り値の暗黙の待機による Run 到達の判定</summary>
public sealed class Effsys014UserAwaitableMoveNextTests
{
    /// <summary>MoveNextAsync の戻り値の待機が Run に到達する列挙子を使う Composition 入口</summary>
    private const string RunningMoveNextAwaitableSource =
        TriggerFixture.Prelude
        + """


            internal struct RunningAwaitable : INotifyCompletion
            {
                public RunningAwaitable GetAwaiter() => this;

                public bool IsCompleted => true;

                public bool GetResult()
                {
                    Trigger.Fire();
                    return false;
                }

                public void OnCompleted(Action continuation)
                {
                }
            }

            internal struct AwaitableSequence
            {
                public AwaitableSequence GetAsyncEnumerator() => this;

                public RunningAwaitable MoveNextAsync() => default;

                public int Current => 0;
            }

            internal static class Host
            {
                internal static async Task ViaAwaitableSequence(AwaitableSequence sequence, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    await foreach (var item in sequence)
                        _ = item;
                }
            }
            """;

    /// <summary>MoveNextAsync の戻り値の利用側の awaitable の待機を Run へ届く呼出しとして扱い入口に例外を与えない判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_withholds_the_boundary_exception_across_a_user_awaitable_move_next()
    {
        var diagnostics = await RunConsumer(RunningMoveNextAwaitableSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 2)"
        );
    }
}
