using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>source から見える helper、field、再帰を隠れ道にしない遅延の追跡</summary>
public sealed class Effsys014IndirectionTests
{
    /// <summary>helper の引数と戻り値、field の書込みを経た遅延に対する診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_tracks_helper_arguments_return_values_and_field_writes()
    {
        var diagnostics = await RunConsumer(
            """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using EffectSystem.Domain;

            namespace Shop.Infrastructure;

            internal sealed class Gateway
            {
                private readonly TimeSpan _initialized = TimeSpan.FromSeconds(1);
                private TimeSpan _stored;

                internal async Task Call(Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
                {
                    await Pause(deadline.Remaining(clock), token);
                    await Task.Delay(Remainder(deadline, clock), token);
                    _stored = deadline.Remaining(clock);
                    await Pause(own, token);
                    await Pause(TimeSpan.FromSeconds(2), token);
                    await Task.Delay(_initialized, token);
                    await Task.Delay(Remainder(deadline, clock) > own ? own : TimeSpan.Zero, token);
                }

                internal Task Wait(CancellationToken token) => Task.Delay(_stored, token);

                private static Task Pause(TimeSpan duration, CancellationToken token) => Task.Delay(duration, token);

                private static TimeSpan Remainder(Deadline deadline, TimeProvider clock) => deadline.Remaining(clock);
            }
            """
        );

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Pause(deadline.Remaining(clock), token)",
            "Task.Delay(Remainder(deadline, clock), token)",
            "Task.Delay(_stored, token)"
        );
    }

    /// <summary>再帰と相互再帰の helper を経た遅延の追跡と、呼出しごとの独立した遅延の非発火</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_summarizes_recursive_helpers_per_call_without_a_cutoff()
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
                internal static async Task Call(Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
                {
                    await Task.Delay(Countdown(deadline.Remaining(clock), 3), token);
                    await Task.Delay(Ping(deadline.Remaining(clock), 4), token);
                    await Task.Delay(Countdown(own, 3), token);
                    await Task.Delay(Ping(own, 4), token);
                }

                private static TimeSpan Countdown(TimeSpan value, int depth) =>
                    depth == 0 ? value : Countdown(value, depth - 1);

                private static TimeSpan Ping(TimeSpan value, int depth) =>
                    depth == 0 ? value : Pong(value, depth - 1);

                private static TimeSpan Pong(TimeSpan value, int depth) =>
                    depth == 0 ? value : Ping(value, depth - 1);
            }
            """
        );

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(Countdown(deadline.Remaining(clock), 3), token)",
            "Task.Delay(Ping(deadline.Remaining(clock), 4), token)"
        );
    }
}
