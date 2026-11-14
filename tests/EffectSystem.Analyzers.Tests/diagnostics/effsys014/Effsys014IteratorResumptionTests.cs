using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>yield return の後に再開する反復子へ届く遅延</summary>
public sealed class Effsys014IteratorResumptionTests
{
    /// <summary>iterator の中断と終了で値の到達を分ける利用例</summary>
    private const string IteratorSource = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static IEnumerable<int> Resumed(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var delay = deadline.Remaining(clock);
                yield return 0;
                _ = Task.Delay(delay, token);
                yield return 1;
            }

            internal static IEnumerable<int> ResumedIndependent(TimeSpan own, CancellationToken token)
            {
                var delay = own;
                yield return 0;
                _ = Task.Delay(delay, token);
                yield return 1;
            }

            internal static IEnumerable<int> Overwritten(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var delay = deadline.Remaining(clock);
                yield return 0;
                delay = TimeSpan.Zero;
                _ = Task.Delay(delay, token);
                yield return 1;
            }

            internal static IEnumerable<int> ResumedInBranch(Deadline deadline, TimeProvider clock, bool wait, CancellationToken token)
            {
                var delay = TimeSpan.Zero;
                if (wait)
                {
                    delay = deadline.Remaining(clock);
                    yield return 0;
                }

                _ = Task.Delay(delay, token);
                yield return 1;
            }

            internal static IEnumerable<int> Terminated(Deadline deadline, TimeProvider clock, bool stop, CancellationToken token)
            {
                var delay = TimeSpan.Zero;
                if (stop)
                {
                    delay = deadline.Remaining(clock);
                    yield break;
                }

                _ = Task.Delay(delay, token);
                yield return 1;
            }
        }
        """;

    /// <summary>yield return の再開と yield break の終了を区別する診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_resumes_after_yield_return_but_not_after_yield_break()
    {
        var diagnostics = await RunConsumer(IteratorSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS014",
            ("Resumed", "Task.Delay(delay, token)"),
            ("ResumedInBranch", "Task.Delay(delay, token)")
        );
    }
}
