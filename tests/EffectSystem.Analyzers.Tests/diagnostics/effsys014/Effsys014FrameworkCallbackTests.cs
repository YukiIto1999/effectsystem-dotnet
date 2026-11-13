using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>受信側の状態に登録済みの callback を引数なしで起動する framework 呼出しが Run を呼ばない境界の例外を与えない判定</summary>
public sealed class Effsys014FrameworkCallbackTests
{
    /// <summary>constructor で EffectRuntime.Run を呼ぶ callback を framework の状態へ登録する Composition の型と引数なしの framework 呼出しで起動する入口群</summary>
    private const string StoredCallbackSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Composition;

        internal sealed class Host
        {
            private readonly CancellationTokenSource _stop = new();
            private readonly TaskCompletionSource _signal = new();
            private readonly Lazy<Task> _lazy;

            internal Host(
                EffectRuntime<NoRequirements> runtime, Effect<NoRequirements, string, int> effect, Deadline incoming)
            {
                _ = _stop.Token.Register(() => Start(runtime, effect, incoming));
                _ = _signal.Task.ContinueWith(
                    previous => Start(runtime, effect, incoming), TaskContinuationOptions.ExecuteSynchronously);
                _lazy = new Lazy<Task>(() => Start(runtime, effect, incoming));
            }

            internal async Task ViaCancel(TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                _stop.Cancel();
                await Task.Delay(Timeout.InfiniteTimeSpan, source.Token);
            }

            internal async Task ViaSignal(TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                _ = _signal.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, source.Token);
            }

            internal async Task ViaLazy(TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                _ = _lazy.Value;
                await Task.Delay(Timeout.InfiniteTimeSpan, source.Token);
            }

            private static Task Start(
                EffectRuntime<NoRequirements> runtime, Effect<NoRequirements, string, int> effect, Deadline deadline) =>
                runtime.Run(effect, deadline, expired => "expired", CancellationToken.None).AsTask();
        }
        """;

    /// <summary>引数の型でなく受信側の登録済み callback を見て Cancel・TrySetResult・Lazy.Value の起動が Run へ届き得ると扱う判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_withholds_the_boundary_exception_across_framework_calls_that_run_stored_callbacks()
    {
        var diagnostics = await RunConsumer(StoredCallbackSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock))",
            "new CancellationTokenSource(deadline.Remaining(clock))",
            "new CancellationTokenSource(deadline.Remaining(clock))"
        );
    }
}
