using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>callback が受け取る callback を経る期限由来の遅延の追跡</summary>
public sealed class Effsys014HigherOrderCallbackTests
{
    /// <summary>高階 callback が呼ぶ恒等 callback の実引数の追跡</summary>
    /// <returns>timeout の生成位置の診断の確認完了</returns>
    [Test]
    public async Task Effsys014_tracks_the_actual_delegate_passed_to_a_callback()
    {
        var diagnostics = await RunConsumer(
            """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal static class Host
            {
                internal static Task Timed(Deadline deadline, TimeProvider clock, CancellationToken token)
                {
                    Func<Func<TimeSpan, TimeSpan>, TimeSpan, TimeSpan> apply = (map, value) => map(value);
                    return Task.Delay(apply(value => value, deadline.Remaining(clock)), token);
                }
            }
            """
        );

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(apply(value => value, deadline.Remaining(clock)), token)"
        );
    }
}
