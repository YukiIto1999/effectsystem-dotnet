using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>using 宣言が所有するブロックの範囲と本体の finally に対する解放の実行位置と実行順序</summary>
public sealed class Effsys014UsingDeclarationScopeTests
{
    /// <summary>using 宣言の所有するブロックの解放位置を分ける利用例</summary>
    private const string ScopeSource = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static async Task Overwritten(IDisposable resource, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    delay = remaining;
                    using var held = resource;
                    delay = TimeSpan.Zero;
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task OutsideTry(IDisposable resource, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                using var held = resource;
                try
                {
                    delay = remaining;
                    return;
                }
                catch (InvalidOperationException)
                {
                    await Task.Delay(delay, token);
                }
            }

            internal static async Task FinallyRestored(IDisposable resource, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    using var held = resource;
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
                    using var held = resource;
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
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }
        }
        """;

    /// <summary>宣言を所有するブロックの終了時の値を追う診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_disposes_a_using_declaration_at_the_end_of_its_own_block_after_inner_finally_blocks()
    {
        var diagnostics = await RunConsumer(ScopeSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS014",
            ("FinallyRestored", "Task.Delay(delay, token)")
        );
    }
}
