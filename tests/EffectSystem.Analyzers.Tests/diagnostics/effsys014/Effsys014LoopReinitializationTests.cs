using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>反復ごとの初期化と前の反復から持ち越す期限由来の値の区別</summary>
public sealed class Effsys014LoopReinitializationTests
{
    /// <summary>反復ごとに初期化する値を誤報せず次の反復へ届く期限由来の値を拒否する診断</summary>
    [Test]
    public async Task Effsys014_distinguishes_iteration_local_resets_from_loop_carried_values()
    {
        var diagnostics = await RunConsumer(
            """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using EffectSystem.Domain;

            namespace Shop.Infrastructure;

            internal static class Gateway
            {
                internal static void ResetEachTime(int count, Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
                {
                    var remaining = deadline.Remaining(clock);
                    for (var index = 0; index < count; index++)
                    {
                        var fresh = own;
                        _ = Task.Delay(fresh, token);
                        fresh = remaining;
                    }
                }

                internal static void Carried(int count, Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
                {
                    var remaining = deadline.Remaining(clock);
                    var carried = own;
                    for (var index = 0; index < count; index++)
                    {
                        _ = Task.Delay(carried, token);
                        carried = remaining;
                    }
                }
            }
            """
        );

        await AssertSites(diagnostics, "EFFSYS014", "Task.Delay(carried, token)");
    }
}
