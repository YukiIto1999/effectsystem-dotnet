using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>中断中の反復子の破棄によって finally へ届く遅延</summary>
public sealed class Effsys014IteratorDisposalTests
{
    /// <summary>再開前の破棄と再開後の上書きが別の状態を finally へ渡す source</summary>
    private const string IteratorSource = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static IEnumerable<int> Suspended(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    delay = remaining;
                    yield return 0;
                    delay = TimeSpan.Zero;
                }
                finally
                {
                    _ = Task.Delay(delay, token);
                }
            }

            internal static IEnumerable<int> WithResource(Deadline deadline, TimeProvider clock, CancellationToken token, IDisposable resource)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    using var held = resource;
                    delay = remaining;
                    yield return 0;
                    delay = TimeSpan.Zero;
                }
                finally
                {
                    _ = Task.Delay(delay, token);
                }
            }

            internal static IEnumerable<int> Independent(TimeSpan own, CancellationToken token)
            {
                var delay = own;
                try { yield return 0; }
                finally { _ = Task.Delay(delay, token); }
            }

            internal static IEnumerable<int> Cleared(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var delay = deadline.Remaining(clock);
                try { yield return 0; }
                finally
                {
                    delay = TimeSpan.Zero;
                    _ = Task.Delay(delay, token);
                }
            }
        }
        """;

    /// <summary>yield の中断位置と再開後の双方を解放経路へ渡し finally 内の上書きを尊重する診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_preserves_suspension_state_until_iterator_disposal()
    {
        var diagnostics = await RunConsumer(IteratorSource);
        await AssertMemberSites(
            diagnostics,
            "EFFSYS014",
            ("Suspended", "Task.Delay(delay, token)"),
            ("WithResource", "Task.Delay(delay, token)")
        );
    }
}
