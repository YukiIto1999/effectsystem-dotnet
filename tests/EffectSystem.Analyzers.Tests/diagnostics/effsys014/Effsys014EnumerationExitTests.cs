using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>列挙を出る経路で実行される解放が失敗して catch へ届く遅延</summary>
public sealed class Effsys014EnumerationExitTests
{
    /// <summary>列挙からの制御移譲で解放へ渡す遅延の利用例</summary>
    private const string ExitSource = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static async Task Broken(IEnumerable<int> items, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    foreach (var item in items)
                    {
                        delay = remaining;
                        break;
                    }

                    return;
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task BrokenIndependent(IEnumerable<int> items, TimeSpan own, CancellationToken token)
            {
                var delay = TimeSpan.Zero;
                try
                {
                    foreach (var item in items)
                    {
                        delay = own;
                        break;
                    }

                    return;
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task Returned(IEnumerable<int> items, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    foreach (var item in items)
                    {
                        delay = remaining;
                        return;
                    }
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task ReturnedIndependent(IEnumerable<int> items, TimeSpan own, CancellationToken token)
            {
                var delay = TimeSpan.Zero;
                try
                {
                    foreach (var item in items)
                    {
                        delay = own;
                        return;
                    }
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task Jumped(IEnumerable<int> items, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    foreach (var item in items)
                    {
                        delay = remaining;
                        goto done;
                    }

                    done:
                    delay = TimeSpan.Zero;
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task JumpedIndependent(IEnumerable<int> items, TimeSpan own, CancellationToken token)
            {
                var delay = TimeSpan.Zero;
                try
                {
                    foreach (var item in items)
                    {
                        delay = own;
                        goto done;
                    }

                    done:
                    delay = TimeSpan.Zero;
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task NestedReturned(IEnumerable<int> items, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    foreach (var batch in items)
                    {
                        foreach (var item in items)
                        {
                            delay = remaining;
                            return;
                        }
                    }
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task Streamed(IAsyncEnumerable<int> items, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    await foreach (var item in items)
                    {
                        delay = remaining;
                        break;
                    }

                    return;
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }
        }
        """;

    /// <summary>列挙を出る break と return と goto の経路で解放が失敗して届く遅延に対する診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_tracks_deadlines_held_when_an_enumeration_exit_fails_to_dispose()
    {
        var diagnostics = await RunConsumer(ExitSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS014",
            ("Broken", "Task.Delay(delay, token)"),
            ("Returned", "Task.Delay(delay, token)"),
            ("Jumped", "Task.Delay(delay, token)"),
            ("NestedReturned", "Task.Delay(delay, token)"),
            ("Streamed", "Task.Delay(delay, token)")
        );
    }
}
