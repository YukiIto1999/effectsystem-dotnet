using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>合体代入が右辺を評価した経路だけで書き込む遅延の由来</summary>
public sealed class Effsys014CoalescingAssignmentTests
{
    /// <summary>合体代入が Deadline 由来の右辺を書き込む場合と、独立した右辺を書き込む場合と、書込み前の Deadline 由来の値を残す場合の入口群</summary>
    private const string CoalescingSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static async Task Written(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                TimeSpan? pending = null;
                pending ??= deadline.Remaining(clock);
                await Task.Delay(pending ?? TimeSpan.Zero, token);
            }

            internal static async Task Independent(Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                TimeSpan? pending = null;
                pending ??= own;
                await Task.Delay(pending ?? TimeSpan.Zero, token);
            }

            internal static async Task Retained(Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                TimeSpan? pending = deadline.Remaining(clock);
                pending ??= own;
                await Task.Delay(pending ?? TimeSpan.Zero, token);
            }
        }
        """;

    /// <summary>右辺を評価した経路と省略した経路の遅延の由来を合わせた診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_joins_executed_and_skipped_coalescing_assignment_paths()
    {
        var diagnostics = await RunConsumer(CoalescingSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(pending ?? TimeSpan.Zero, token)",
            "Task.Delay(pending ?? TimeSpan.Zero, token)"
        );
    }

    /// <summary>捕捉した変数への条件付き書込みを含む遅延の由来</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_tracks_coalescing_writes_through_captured_variables()
    {
        const string source = """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using EffectSystem.Domain;
            namespace Shop.Infrastructure;
            internal static class Gateway
            {
                internal static async Task Written(Deadline deadline, TimeProvider clock, CancellationToken token)
                {
                    TimeSpan? pending = null;
                    void Fill() => pending ??= deadline.Remaining(clock);
                    Fill();
                    await Task.Delay(pending ?? TimeSpan.Zero, token);
                }
                internal static async Task Independent(TimeSpan own, CancellationToken token)
                {
                    TimeSpan? pending = null;
                    void Fill() => pending ??= own;
                    Fill();
                    await Task.Delay(pending ?? TimeSpan.Zero, token);
                }
            }
            """;
        var diagnostics = await RunConsumer(source);
        await AssertSites(diagnostics, "EFFSYS014", "Task.Delay(pending ?? TimeSpan.Zero, token)");
    }
}
