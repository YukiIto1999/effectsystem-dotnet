using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>非同期の解放で interface より優先される public pattern の選択</summary>
public sealed class Effsys014AsyncPatternDisposalTests
{
    /// <summary>await using と await foreach が選ぶ public DisposeAsync だけによる Run 到達の判定</summary>
    /// <returns>選ばれた解放が Run へ届く入口だけの timeout の診断の確認完了</returns>
    [Test]
    public async Task Effsys014_follows_async_patterns_instead_of_unselected_interface_members()
    {
        var diagnostics = await RunConsumer(
            TriggerFixture.Prelude
                + """

                internal sealed class RunningPattern : IAsyncDisposable
                {
                    public RunningPattern GetAsyncEnumerator() => this;
                    public ValueTask<bool> MoveNextAsync() => default;
                    public int Current => 0;
                    public ValueTask DisposeAsync() { Trigger.Fire(); return default; }
                    ValueTask IAsyncDisposable.DisposeAsync() => default;
                }

                internal sealed class SafePattern : IAsyncDisposable
                {
                    public SafePattern GetAsyncEnumerator() => this;
                    public ValueTask<bool> MoveNextAsync() => default;
                    public int Current => 0;
                    public ValueTask DisposeAsync() => default;
                    ValueTask IAsyncDisposable.DisposeAsync() { Trigger.Fire(); return default; }
                }

                internal static class Host
                {
                    internal static async Task ViaRunningResource(RunningPattern resource, TimeProvider clock)
                    {
                        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                        using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                        await using (resource) { }
                    }

                    internal static async Task ViaSafeResource(SafePattern resource, TimeProvider clock)
                    {
                        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                        using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                        await using (resource) { }
                    }

                    internal static async Task ViaRunningEnumerator(RunningPattern resource, TimeProvider clock)
                    {
                        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                        using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                        await foreach (var item in resource) _ = item;
                    }

                    internal static async Task ViaSafeEnumerator(SafePattern resource, TimeProvider clock)
                    {
                        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                        using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                        await foreach (var item in resource) _ = item;
                    }
                }
                """
        );

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 2)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 4)"
        );
    }
}
