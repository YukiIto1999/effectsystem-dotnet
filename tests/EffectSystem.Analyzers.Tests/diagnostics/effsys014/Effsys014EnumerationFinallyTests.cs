using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>列挙の本体の finally と catch に対する出口の解放の実行順序と実行位置</summary>
public sealed class Effsys014EnumerationFinallyTests
{
    /// <summary>列挙本体の finally と解放の実行順序を分ける利用例</summary>
    private const string FinallySource = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static async Task BreakRestored(IEnumerable<int> items, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    foreach (var item in items)
                    {
                        try
                        {
                            delay = TimeSpan.Zero;
                            break;
                        }
                        finally
                        {
                            delay = remaining;
                        }
                    }

                    delay = TimeSpan.Zero;
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task BreakFinalizedAway(IEnumerable<int> items, Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    foreach (var item in items)
                    {
                        try
                        {
                            delay = remaining;
                            break;
                        }
                        finally
                        {
                            delay = own;
                        }
                    }

                    delay = TimeSpan.Zero;
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task ReturnRestored(IEnumerable<int> items, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    foreach (var item in items)
                    {
                        try
                        {
                            delay = TimeSpan.Zero;
                            return;
                        }
                        finally
                        {
                            delay = remaining;
                        }
                    }
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task ReturnFinalizedAway(IEnumerable<int> items, Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    foreach (var item in items)
                    {
                        try
                        {
                            delay = remaining;
                            return;
                        }
                        finally
                        {
                            delay = own;
                        }
                    }
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task NestedFinalizedAway(IEnumerable<int> items, Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    foreach (var batch in items)
                    {
                        try
                        {
                            foreach (var item in items)
                            {
                                delay = remaining;
                                return;
                            }
                        }
                        finally
                        {
                            delay = own;
                        }
                    }
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task InnerCatch(IEnumerable<int> items, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    foreach (var item in items)
                    {
                        try
                        {
                            delay = remaining;
                            break;
                        }
                        catch (InvalidOperationException)
                        {
                            await Task.Delay(delay, CancellationToken.None);
                        }
                    }

                    delay = TimeSpan.Zero;
                }
                catch (InvalidOperationException)
                {
                    await Task.Delay(delay, token);
                }
            }
        }
        """;

    /// <summary>内側の handler へ解放の例外を渡さない実行順序の検査</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_disposes_an_enumeration_after_inner_finally_blocks_and_outside_inner_catches()
    {
        var diagnostics = await RunConsumer(FinallySource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS014",
            ("BreakRestored", "Task.Delay(delay, token)"),
            ("ReturnRestored", "Task.Delay(delay, token)"),
            ("InnerCatch", "Task.Delay(delay, token)")
        );
    }
}
