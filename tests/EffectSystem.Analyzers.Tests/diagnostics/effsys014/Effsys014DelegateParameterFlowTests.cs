using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>helper が呼ぶ delegate 引数の結果に残る Deadline 由来の追跡</summary>
public sealed class Effsys014DelegateParameterFlowTests
{
    /// <summary>delegate 引数の結果を helper の内部で timeout へ渡す hop 群と、期限と無関係な呼出し</summary>
    private const string SinkSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Direct(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Wait(deadline.Remaining, clock, token);

            internal static Task Relayed(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Relay(deadline.Remaining, clock, token);

            internal static Task Aliased(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                WaitViaAlias(deadline.Remaining, clock, token);

            internal static Task Adjusted(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                WaitAdjusted(span => span, deadline.Remaining(clock), token);

            internal static Task Independent(TimeProvider clock, CancellationToken token) =>
                Wait(Limit, clock, token);

            internal static Task IndependentAdjusted(CancellationToken token) =>
                WaitAdjusted(span => span, TimeSpan.FromSeconds(1), token);

            private static Task Wait(Func<TimeProvider, TimeSpan> source, TimeProvider clock, CancellationToken token) =>
                Task.Delay(source(clock), token);

            private static Task Relay(Func<TimeProvider, TimeSpan> source, TimeProvider clock, CancellationToken token) =>
                Wait(source, clock, token);

            private static Task WaitViaAlias(
                Func<TimeProvider, TimeSpan> source, TimeProvider clock, CancellationToken token)
            {
                var callback = source;
                return Task.Delay(callback(clock), token);
            }

            private static Task WaitAdjusted(Func<TimeSpan, TimeSpan> adjust, TimeSpan raw, CancellationToken token) =>
                Task.Delay(adjust(raw), token);

            private static TimeSpan Limit(TimeProvider clock) => TimeSpan.FromSeconds(5);
        }
        """;

    /// <summary>delegate 引数の結果を helper が member へ書く hop 群と、delegate 自体を member へ保存する hop 群</summary>
    private const string MemberSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal sealed class Gateway
        {
            private TimeSpan _delay;
            private TimeSpan _independent;
            private Func<TimeProvider, TimeSpan>? _remaining;

            internal Task ViaResult(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Store(deadline.Remaining, clock);
                return Task.Delay(_delay, token);
            }

            internal Task ViaStoredDelegate(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Remember(deadline.Remaining);
                return Task.Delay(_remaining!(clock), token);
            }

            internal Task Independent(TimeProvider clock, CancellationToken token)
            {
                Keep(Limit, clock);
                return Task.Delay(_independent, token);
            }

            private void Store(Func<TimeProvider, TimeSpan> source, TimeProvider clock) => _delay = source(clock);

            private void Remember(Func<TimeProvider, TimeSpan> remaining) => _remaining = remaining;

            private void Keep(Func<TimeProvider, TimeSpan> source, TimeProvider clock) => _independent = source(clock);

            private static TimeSpan Limit(TimeProvider clock) => TimeSpan.FromSeconds(5);
        }
        """;

    /// <summary>primary constructor の delegate 引数を型の状態として呼ぶ型と、期限と無関係な delegate だけを受ける型</summary>
    private const string CapturedSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal sealed class Poller(Func<TimeProvider, TimeSpan> remaining)
        {
            internal Task Poll(TimeProvider clock, CancellationToken token) =>
                Task.Delay(remaining(clock), token);
        }

        internal sealed class Steady(Func<TimeProvider, TimeSpan> limit)
        {
            internal Task Poll(TimeProvider clock, CancellationToken token) =>
                Task.Delay(limit(clock), token);
        }

        internal static class Host
        {
            internal static Poller Build(Deadline deadline) => new(deadline.Remaining);

            internal static Steady Hold() => new(Limit);

            private static TimeSpan Limit(TimeProvider clock) => TimeSpan.FromSeconds(5);
        }
        """;

    /// <summary>delegate 引数の結果が helper の内部の timeout の生成へ届く流れの診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_a_delegate_parameter_result_into_a_helper_timeout()
    {
        var diagnostics = await RunConsumer(SinkSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Wait(deadline.Remaining, clock, token)",
            "Relay(deadline.Remaining, clock, token)",
            "WaitViaAlias(deadline.Remaining, clock, token)",
            "WaitAdjusted(span => span, deadline.Remaining(clock), token)"
        );
    }

    /// <summary>delegate 引数の結果と delegate 自体が helper の member への書込みを経て timeout へ届く流れの診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_a_delegate_parameter_through_a_helper_member_write_into_a_timeout()
    {
        var diagnostics = await RunConsumer(MemberSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(_delay, token)",
            "Task.Delay(_remaining!(clock), token)"
        );
    }

    /// <summary>constructor に渡した delegate が型の状態として呼ばれて timeout へ届く流れの診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_a_delegate_passed_to_a_primary_constructor_into_a_timeout()
    {
        var diagnostics = await RunConsumer(CapturedSource);

        await AssertSites(diagnostics, "EFFSYS014", "Task.Delay(remaining(clock), token)");
    }
}
