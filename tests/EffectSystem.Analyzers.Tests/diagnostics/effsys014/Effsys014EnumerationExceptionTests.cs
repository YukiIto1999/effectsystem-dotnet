using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>列挙の失敗で catch へ届く前の反復の遅延</summary>
public sealed class Effsys014EnumerationExceptionTests
{
    /// <summary>反復の本体で代入した遅延と Deadline と無関係な遅延が catch の中の待機へ届く入口群</summary>
    private const string EnumerationSource = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static async Task Enumerated(IEnumerable<int> items, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    foreach (var item in items)
                        delay = remaining;
                }
                catch (InvalidOperationException)
                {
                    await Task.Delay(delay, token);
                }
            }

            internal static async Task Independent(IEnumerable<int> items, TimeSpan own, CancellationToken token)
            {
                var delay = TimeSpan.Zero;
                try
                {
                    foreach (var item in items)
                        delay = own;
                }
                catch (InvalidOperationException)
                {
                    await Task.Delay(delay, token);
                }
            }
        }
        """;

    /// <summary>前の反復で代入した遅延が次の列挙の失敗で届く経路に対する診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_tracks_deadlines_assigned_before_an_enumeration_step_throws()
    {
        var diagnostics = await RunConsumer(EnumerationSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS014",
            ("Enumerated", "Task.Delay(delay, token)")
        );
    }
}
