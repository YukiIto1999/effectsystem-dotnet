using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>派生型が interface を再実装できる awaiter の継続登録による境界の除外</summary>
public sealed class Effsys014AwaitReimplementationTests
{
    /// <summary>非 virtual な継続登録を派生先の interface の再実装で置き換えた awaiter を待つ Composition 入口</summary>
    private const string ReimplementedSource =
        TriggerFixture.Prelude
        + """


            internal class OpenAwaiter : INotifyCompletion
            {
                private Action? _continuation;

                public OpenAwaiter GetAwaiter() => this;

                public bool IsCompleted => false;

                public void GetResult()
                {
                }

                public void OnCompleted(Action continuation) => _continuation = continuation;
            }

            internal sealed class ReimplementedAwaiter : OpenAwaiter, INotifyCompletion
            {
                private Action? _continuation;

                public new void OnCompleted(Action continuation)
                {
                    Trigger.Fire();
                    _continuation = continuation;
                }
            }

            internal static class Host
            {
                internal static async Task ViaOpenAwaiter(OpenAwaiter awaitable, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    await awaitable;
                }
            }
            """;

    /// <summary>派生型の再実装が実行時の継続の呼出し先を変え得る非 sealed な awaiter を待つ入口に例外を与えない判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_withholds_the_boundary_exception_for_an_open_awaiter_whose_interface_can_be_reimplemented()
    {
        var diagnostics = await RunConsumer(ReimplementedSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 2)"
        );
    }
}
