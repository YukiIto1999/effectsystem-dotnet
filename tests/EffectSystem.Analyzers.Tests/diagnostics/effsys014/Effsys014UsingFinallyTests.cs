using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>using 文の本体の finally と catch に対する解放の実行順序と実行位置</summary>
public sealed class Effsys014UsingFinallyTests
{
    /// <summary>using 本体の finally と解放の実行順序を分ける利用例</summary>
    private const string FinallySource = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static async Task FinallyRestored(IDisposable resource, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    using (resource)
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

            internal static async Task FinallyFinalizedAway(IDisposable resource, Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    using (resource)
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

            internal static async Task InnerCatch(IDisposable resource, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    using (resource)
                    {
                        try
                        {
                            delay = remaining;
                            return;
                        }
                        catch (InvalidOperationException)
                        {
                            await Task.Delay(delay, CancellationToken.None);
                        }
                    }
                }
                catch (InvalidOperationException)
                {
                    await Task.Delay(delay, token);
                }
            }
        }
        """;

    /// <summary>本体の finally を通過した後の遅延と本体の catch の外で失敗する解放に対する診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_disposes_a_using_statement_after_inner_finally_blocks_and_outside_inner_catches()
    {
        var diagnostics = await RunConsumer(FinallySource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS014",
            ("FinallyRestored", "Task.Delay(delay, token)"),
            ("InnerCatch", "Task.Delay(delay, token)")
        );
    }
}
