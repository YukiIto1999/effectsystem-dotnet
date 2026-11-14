using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>列挙子の解放を compiler が実行する foreach と実行しない foreach の出口</summary>
public sealed class Effsys014EnumerationCleanupTests
{
    /// <summary>列挙子の解放の有無を分ける break の利用例</summary>
    private const string CleanupSource = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal readonly struct Held
        {
            public HeldCursor GetEnumerator() => default;
        }

        internal struct HeldCursor : IDisposable
        {
            public int Current => 0;

            public bool MoveNext() => false;

            public void Dispose()
            {
            }
        }

        internal readonly struct Counter
        {
            public CounterCursor GetEnumerator() => default;
        }

        internal struct CounterCursor
        {
            public int Current => 0;

            public bool MoveNext() => false;
        }

        internal static class Gateway
        {
            internal static async Task OverSequence(IEnumerable<int> items, Deadline deadline, TimeProvider clock, CancellationToken token)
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

            internal static async Task OverDisposableCursor(Held items, Deadline deadline, TimeProvider clock, CancellationToken token)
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

            internal static async Task OverArray(int[] items, Deadline deadline, TimeProvider clock, CancellationToken token)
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

            internal static async Task OverText(string items, Deadline deadline, TimeProvider clock, CancellationToken token)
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

            internal static Task OverSpan(ReadOnlySpan<int> items, Deadline deadline, TimeProvider clock, CancellationToken token)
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

                }
                catch (InvalidOperationException)
                {
                    return Task.Delay(delay, token);
                }

                return Task.CompletedTask;
            }

            internal static async Task OverCounter(Counter items, Deadline deadline, TimeProvider clock, CancellationToken token)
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
        }
        """;

    /// <summary>解放を持つ列挙子だけが出口で失敗する経路を持つ診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_adds_a_disposal_failure_path_only_when_the_enumerator_has_cleanup()
    {
        var diagnostics = await RunConsumer(CleanupSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS014",
            ("OverSequence", "Task.Delay(delay, token)"),
            ("OverDisposableCursor", "Task.Delay(delay, token)")
        );
    }
}
