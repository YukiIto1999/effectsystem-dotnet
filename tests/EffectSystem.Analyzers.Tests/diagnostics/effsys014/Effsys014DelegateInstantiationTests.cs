using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>同じ helper の異なる呼出しで束縛した callback の結果の分離</summary>
public sealed class Effsys014DelegateInstantiationTests
{
    /// <summary>helper の呼出しを経て選択した callback の結果だけによる期限由来の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_keeps_callback_results_separate_across_repeated_helper_instantiations()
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
                    choose(Apply(map, input), Apply(map, TimeSpan.FromSeconds(1)));

                private static TimeSpan Apply(Func<TimeSpan, TimeSpan> map, TimeSpan value) => map(value);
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
