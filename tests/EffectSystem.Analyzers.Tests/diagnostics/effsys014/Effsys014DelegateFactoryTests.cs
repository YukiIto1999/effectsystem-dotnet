using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>source で見える factory と record の状態が返す delegate を経た Deadline 由来の追跡</summary>
public sealed class Effsys014DelegateFactoryTests
{
    /// <summary>Deadline 由来の delegate を返す factory を呼ぶ hop 群と期限と無関係な delegate を返す factory を呼ぶ hop 群</summary>
    private const string RemainingFactorySource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Direct(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(RemainingOf(deadline)(clock), token);

            internal static Task Aliased(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var remaining = RemainingOf(deadline);
                return Task.Delay(remaining(clock), token);
            }

            internal static Task Captured(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Capture(deadline)(clock), token);

            internal static Task Forwarded(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Pass(deadline.Remaining)(clock), token);

            internal static Task NestedForwarded(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Pass(Pass(deadline.Remaining))(clock), token);

            internal static Task Alternatives(Deadline deadline, bool flag, TimeProvider clock, CancellationToken token) =>
                Task.Delay((flag ? Pass(Limit) : Pass(deadline.Remaining))(clock), token);

            internal static Task IndependentNested(TimeProvider clock, CancellationToken token) =>
                Task.Delay(Pass(Pass(Limit))(clock), token);

            internal static Task Endless(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Spin(deadline.Remaining)(clock), token);

            internal static Task Independent(TimeProvider clock, CancellationToken token) =>
                Task.Delay(Steady()(clock), token);

            internal static Task IndependentForwarded(TimeProvider clock, CancellationToken token) =>
                Task.Delay(Pass(Limit)(clock), token);

            private static Func<TimeProvider, TimeSpan> RemainingOf(Deadline deadline) => deadline.Remaining;

            private static Func<TimeProvider, TimeSpan> Capture(Deadline deadline) => clock => deadline.Remaining(clock);

            private static Func<TimeProvider, TimeSpan> Pass(Func<TimeProvider, TimeSpan> source) => source;

            private static Func<TimeProvider, TimeSpan> Spin(Func<TimeProvider, TimeSpan> source) => Spin(source);

            private static Func<TimeProvider, TimeSpan> Steady() => _ => TimeSpan.FromSeconds(5);

            private static TimeSpan Limit(TimeProvider clock) => TimeSpan.FromSeconds(5);
        }
        """;

    /// <summary>Task.Delay を指す delegate を返す factory と getter を呼ぶ hop 群と期限と無関係な遅延を渡す hop 群</summary>
    private const string SinkFactorySource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task ViaFactory(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Sleeper()(deadline.Remaining(clock), token);

            internal static Task ViaAlias(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var sleep = Sleeper();
                return sleep(deadline.Remaining(clock), token);
            }

            internal static Task ViaGetter(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Sleep(deadline.Remaining(clock), token);

            internal static Task Independent(CancellationToken token) =>
                Sleeper()(TimeSpan.FromSeconds(1), token);

            internal static Task IndependentGetter(CancellationToken token) =>
                Sleep(TimeSpan.FromSeconds(1), token);

            private static Func<TimeSpan, CancellationToken, Task> Sleeper() => Task.Delay;

            private static Func<TimeSpan, CancellationToken, Task> Sleep => Task.Delay;
        }
        """;

    /// <summary>record の positional delegate property を constructor と with で初期化する hop 群と期限と無関係な delegate だけを受ける record</summary>
    private const string RecordSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal sealed record Poller(Func<TimeProvider, TimeSpan> Remaining)
        {
            internal Task Poll(TimeProvider clock, CancellationToken token) =>
                Task.Delay(Remaining(clock), token);
        }

        internal sealed record Steady(Func<TimeProvider, TimeSpan> Limit)
        {
            internal Task Poll(TimeProvider clock, CancellationToken token) =>
                Task.Delay(Limit(clock), token);
        }

        internal sealed record Reconfigured(Func<TimeProvider, TimeSpan> Source)
        {
            internal Task Poll(TimeProvider clock, CancellationToken token) =>
                Task.Delay(Source(clock), token);
        }

        internal static class Host
        {
            internal static Poller Build(Deadline deadline) => new(deadline.Remaining);

            internal static Steady Hold() => new(LimitOf);

            internal static Reconfigured Swap(Reconfigured current, Deadline deadline) =>
                current with { Source = deadline.Remaining };

            internal static Reconfigured Start() => new(LimitOf);

            private static TimeSpan LimitOf(TimeProvider clock) => TimeSpan.FromSeconds(5);
        }
        """;

    /// <summary>factory が返す Remaining の method group と lambda と受け取った delegate を呼んだ値の timeout への流入の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_a_delegate_returned_by_a_source_factory_into_a_timeout()
    {
        var diagnostics = await RunConsumer(RemainingFactorySource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(RemainingOf(deadline)(clock), token)",
            "Task.Delay(remaining(clock), token)",
            "Task.Delay(Capture(deadline)(clock), token)",
            "Task.Delay(Pass(deadline.Remaining)(clock), token)",
            "Task.Delay(Pass(Pass(deadline.Remaining))(clock), token)",
            "Task.Delay((flag ? Pass(Limit) : Pass(deadline.Remaining))(clock), token)"
        );
    }

    /// <summary>factory と getter が返す Task.Delay の delegate へ渡した Deadline 由来の遅延の timeout への流入の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_a_timeout_sink_delegate_returned_by_a_factory_or_getter()
    {
        var diagnostics = await RunConsumer(SinkFactorySource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Sleeper()(deadline.Remaining(clock), token)",
            "sleep(deadline.Remaining(clock), token)",
            "Sleep(deadline.Remaining(clock), token)"
        );
    }

    /// <summary>record の positional delegate property が constructor と with で受けた Remaining の timeout への流入の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_a_delegate_initialized_into_a_record_positional_property()
    {
        var diagnostics = await RunConsumer(RecordSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(Remaining(clock), token)",
            "Task.Delay(Source(clock), token)"
        );
    }
}
