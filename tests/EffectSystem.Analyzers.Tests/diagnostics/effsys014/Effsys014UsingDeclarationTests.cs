using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>using 宣言が囲むブロックを出るときの解放が失敗して catch へ届く遅延</summary>
public sealed class Effsys014UsingDeclarationTests
{
    /// <summary>using 宣言の終了経路で解放へ届く遅延の利用例</summary>
    private const string ExitSource = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static async Task Returned(IDisposable resource, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    using var held = resource;
                    delay = remaining;
                    return;
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task ReturnedIndependent(IDisposable resource, TimeSpan own, CancellationToken token)
            {
                var delay = TimeSpan.Zero;
                try
                {
                    using var held = resource;
                    delay = own;
                    return;
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task Completed(IDisposable resource, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    {
                        using var held = resource;
                        delay = remaining;
                    }

                    delay = TimeSpan.Zero;
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task Broken(IDisposable resource, int[] values, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    foreach (var value in values)
                    {
                        using var held = resource;
                        delay = remaining;
                        break;
                    }

                    delay = TimeSpan.Zero;
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task Awaited(IAsyncDisposable resource, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    await using var held = resource;
                    delay = remaining;
                    return;
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }

            internal static async Task Stacked(IDisposable first, IDisposable second, Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = deadline.Remaining(clock);
                var delay = TimeSpan.Zero;
                try
                {
                    using var outer = first;
                    using var inner = second;
                    delay = remaining;
                    return;
                }
                catch (InvalidOperationException)
                {
                }

                await Task.Delay(delay, token);
            }
        }
        """;

    /// <summary>using 宣言のブロックの完了と return と break の経路で解放が失敗して届く遅延に対する診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_tracks_deadlines_held_when_a_using_declaration_fails_to_dispose()
    {
        var diagnostics = await RunConsumer(ExitSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS014",
            ("Returned", "Task.Delay(delay, token)"),
            ("Completed", "Task.Delay(delay, token)"),
            ("Broken", "Task.Delay(delay, token)"),
            ("Awaited", "Task.Delay(delay, token)"),
            ("Stacked", "Task.Delay(delay, token)")
        );
    }
}
