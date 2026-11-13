using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>同じ callback の異なる呼出しが返す値の由来の分離</summary>
public sealed class Effsys014DelegateCallSiteTests
{
    /// <summary>二つの callback 呼出しのうち選択された結果だけから timeout へ伝わる由来の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_keeps_callback_call_sites_separate_when_another_callback_selects_a_result()
    {
        const string source = """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using EffectSystem.Domain;

            namespace Shop.Infrastructure;

            internal static class Gateway
            {
                internal static Task Independent(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                    Task.Delay(Select(span => span, (first, second) => second, deadline.Remaining(clock)), token);

                internal static Task Derived(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                    Task.Delay(Select(span => span, (first, second) => first, deadline.Remaining(clock)), token);

                private static TimeSpan Select(
                    Func<TimeSpan, TimeSpan> map,
                    Func<TimeSpan, TimeSpan, TimeSpan> choose,
                    TimeSpan input) =>
                    choose(map(input), map(TimeSpan.FromSeconds(1)));
            }
            """;

        var diagnostics = await RunConsumer(source);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(Select(span => span, (first, second) => first, deadline.Remaining(clock)), token)"
        );
    }
}
