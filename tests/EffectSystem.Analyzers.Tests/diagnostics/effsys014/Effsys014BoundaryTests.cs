using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>Run を呼ばない境界だけの timeout 所有の例外</summary>
public sealed class Effsys014BoundaryTests
{
    /// <summary>入口ごとに別々の判定が必要な同じ型の Composition 入口群</summary>
    private const string PerEntrySource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Composition;

        internal sealed class Pump
        {
            internal async Task Poll(TimeProvider clock, CancellationToken token)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(30));
                using var source = CancellationTokenSource.CreateLinkedTokenSource(token);
                source.CancelAfter(deadline.Remaining(clock));
                await Task.Delay(Timeout.InfiniteTimeSpan, source.Token);
            }

            internal async ValueTask<EffectExit<string, int>> Serve(
                EffectRuntime<NoRequirements> runtime, Effect<NoRequirements, string, int> effect,
                TimeProvider clock, CancellationToken token)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(30));
                using var source = CancellationTokenSource.CreateLinkedTokenSource(token);
                source.CancelAfter(deadline.Remaining(clock));
                return await runtime.Run(effect, deadline, _ => "expired", source.Token);
            }

            internal async Task Forward(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                using var source = CancellationTokenSource.CreateLinkedTokenSource(token);
                source.CancelAfter(deadline.Remaining(clock));
                await Task.Delay(Timeout.InfiniteTimeSpan, source.Token);
            }
        }
        """;

    /// <summary>local function、遅延 callback、helper が Run へ到達する Composition 入口群</summary>
    private const string ReachableRunSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Composition;

        internal static class Host
        {
            internal static async Task Deferred(
                EffectRuntime<NoRequirements> runtime, Effect<NoRequirements, string, int> effect,
                TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                var run = async () => await runtime.Run(effect, deadline, _ => "expired", source.Token);
                await run();
            }

            internal static async Task ViaHelper(
                EffectRuntime<NoRequirements> runtime, Effect<NoRequirements, string, int> effect,
                TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                await Execute(runtime, effect, deadline, source.Token);
            }

            internal static async Task ViaLocalFunction(
                EffectRuntime<NoRequirements> runtime, Effect<NoRequirements, string, int> effect,
                TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                async Task RunLocal() => _ = await runtime.Run(effect, deadline, _ => "expired", source.Token);
                await RunLocal();
            }

            internal static async Task Clean(TimeProvider clock, CancellationToken token)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                await Task.Delay(Timeout.InfiniteTimeSpan, source.Token);
                await Unrelated(token);
            }

            private static async Task Execute(
                EffectRuntime<NoRequirements> runtime, Effect<NoRequirements, string, int> effect,
                Deadline deadline, CancellationToken token) =>
                _ = await runtime.Run(effect, deadline, _ => "expired", token);

            private static Task Unrelated(CancellationToken token) => Task.Delay(Timeout.InfiniteTimeSpan, token);
        }
        """;

    /// <summary>同じ型の無関係な入口が互いの妥当性を変えない境界の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_decides_the_boundary_exception_per_entry_not_per_type()
    {
        var diagnostics = await RunConsumer(PerEntrySource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "source.CancelAfter(deadline.Remaining(clock))",
            "source.CancelAfter(deadline.Remaining(clock))"
        );
    }

    /// <summary>local function、遅延 callback、helper を経た Run の到達による境界の否定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_rejects_a_boundary_whose_call_graph_reaches_run()
    {
        var diagnostics = await RunConsumer(ReachableRunSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock))",
            "new CancellationTokenSource(deadline.Remaining(clock))",
            "new CancellationTokenSource(deadline.Remaining(clock))"
        );
    }
}
