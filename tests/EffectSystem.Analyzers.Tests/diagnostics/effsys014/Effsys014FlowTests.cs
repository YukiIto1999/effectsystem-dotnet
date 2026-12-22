using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>Remaining と Budget から導く遅延の式の流れ</summary>
public sealed class Effsys014FlowTests
{
    /// <summary>別名、算術、変換、選択、最小と最大を経た遅延に対する診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_tracks_remaining_and_budget_through_aliases_arithmetic_and_selection()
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
                    var aliased = deadline.Remaining(clock);
                    var reassigned = own;
                    reassigned = aliased;
                    var halved = aliased / 2;
                    var margin = aliased - TimeSpan.FromMilliseconds(10);
                    var shortest = TimeSpan.FromTicks(Math.Min(own.Ticks, aliased.Ticks));
                    var longest = TimeSpan.FromMilliseconds(Math.Max(own.TotalMilliseconds, aliased.TotalMilliseconds));
                    var chosen = token.IsCancellationRequested ? aliased : own;
                    var coalesced = (TimeSpan?)aliased ?? own;
                    var budget = deadline.Budget - clock.GetElapsedTime(0);
                    var budgetLocal = deadline.Budget;
                    var viaBudget = budgetLocal / 2;
                    await Task.Delay(aliased, token);
                    await Task.Delay(reassigned, token);
                    await Task.Delay(halved, token);
                    await Task.Delay(margin, token);
                    await Task.Delay(shortest, token);
                    await Task.Delay(longest, token);
                    await Task.Delay(chosen, token);
                    await Task.Delay(coalesced, token);
                    await Task.Delay(budget, token);
                    await Task.Delay(viaBudget, token);
                }
            }
            """
        );

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(aliased, token)",
            "Task.Delay(reassigned, token)",
            "Task.Delay(halved, token)",
            "Task.Delay(margin, token)",
            "Task.Delay(shortest, token)",
            "Task.Delay(longest, token)",
            "Task.Delay(chosen, token)",
            "Task.Delay(coalesced, token)",
            "Task.Delay(budget, token)",
            "Task.Delay(viaBudget, token)"
        );
    }

    /// <summary>捕捉した local、local function、既知の delegate target、Try callback の引数を経た遅延に対する診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_tracks_captured_values_local_functions_known_delegates_and_callback_deadlines()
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
                internal static async Task Call(Deadline deadline, TimeProvider clock, CancellationToken token)
                {
                    var remaining = deadline.Remaining(clock);
                    Func<Task> deferred = () => Task.Delay(remaining, token);
                    async Task Local() => await Task.Delay(deadline.Remaining(clock), token);
                    Func<TimeSpan, Task> sink = Task.Delay;
                    await deferred();
                    await Local();
                    await sink(remaining);
                }

                internal static Effect<NoRequirements, string, int> Create(
                    EffectContext<NoRequirements, string> context, TimeProvider clock) =>
                    context.Try<int>(
                        async (_, callbackDeadline, token) =>
                        {
                            await Task.Delay(callbackDeadline.Remaining(clock), token);
                            return 1;
                        },
                        _ => "failed");
            }
            """
        );

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(remaining, token)",
            "Task.Delay(deadline.Remaining(clock), token)",
            "sink(remaining)",
            "Task.Delay(callbackDeadline.Remaining(clock), token)"
        );
    }

    /// <summary>後続の代入で Deadline 由来でなくなった遅延と、制御依存だけの値に対する診断の非発火</summary>
    /// <returns>診断数の比較完了</returns>
    [Test]
    public async Task Effsys014_is_flow_sensitive_and_ignores_control_dependence_only()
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
                    var cleaned = deadline.Remaining(clock);
                    cleaned = own;
                    await Task.Delay(cleaned, token);
                    var pause = deadline.Remaining(clock) > own ? TimeSpan.FromSeconds(1) : TimeSpan.FromSeconds(2);
                    await Task.Delay(pause, token);
                }
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS014"))
            .IsEqualTo(0);
    }
}
