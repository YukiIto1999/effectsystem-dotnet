using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>受け取った delegate 引数への再代入を経て timeout へ届く Deadline 由来の遅延の追跡</summary>
public sealed class Effsys014DelegateReassignmentTests
{
    /// <summary>delegate の再代入を行う helper を経た遅延の由来が異なる hop 群</summary>
    private const string ReassignedSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Overwritten(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Constant(() => deadline.Remaining(clock))(), token);

            internal static Task Fixed(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Replaced(() => deadline.Remaining(clock)), token);

            internal static Task Rebound(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Rebind(() => TimeSpan.FromSeconds(1), deadline, clock)(), token);

            internal static Task Conditional(Deadline deadline, TimeProvider clock, bool flag, CancellationToken token) =>
                Task.Delay(Maybe(() => deadline.Remaining(clock), flag)(), token);

            internal static Task LateWrite(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Snapshot(() => deadline.Remaining(clock))(), token);

            internal static Task Partly(Deadline deadline, TimeProvider clock, bool flag, CancellationToken token) =>
                Task.Delay(Sometimes(() => deadline.Remaining(clock), flag), token);

            private static Func<TimeSpan> Constant(Func<TimeSpan> source)
            {
                source = () => TimeSpan.FromSeconds(1);
                return source;
            }

            private static TimeSpan Replaced(Func<TimeSpan> source)
            {
                source = () => TimeSpan.FromSeconds(1);
                return source();
            }

            private static Func<TimeSpan> Rebind(Func<TimeSpan> source, Deadline limit, TimeProvider clock)
            {
                source = () => limit.Remaining(clock);
                return source;
            }

            private static Func<TimeSpan> Maybe(Func<TimeSpan> source, bool flag)
            {
                if (flag)
                    source = () => TimeSpan.FromSeconds(1);

                return source;
            }

            private static Func<TimeSpan> Snapshot(Func<TimeSpan> source)
            {
                var kept = source;
                source = () => TimeSpan.FromSeconds(1);
                return kept;
            }

            private static TimeSpan Sometimes(Func<TimeSpan> source, bool flag)
            {
                if (flag)
                    source = () => TimeSpan.FromSeconds(1);

                return source();
            }
        }
        """;

    /// <summary>再代入後に呼ぶ delegate の実引数の使用が異なる hop 群</summary>
    private const string InPlaceSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Resolved(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Reassigned(() => TimeSpan.FromSeconds(1), deadline, clock), token);

            internal static Task Superseded(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Overwritten(() => deadline.Remaining(clock)), token);

            private static TimeSpan Reassigned(Func<TimeSpan> source, Deadline limit, TimeProvider clock)
            {
                source = () => limit.Remaining(clock);
                return source();
            }

            private static TimeSpan Overwritten(Func<TimeSpan> source)
            {
                source = () => TimeSpan.FromSeconds(1);
                return source();
            }
        }
        """;

    /// <summary>実際の呼出し位置へ到達する delegate の定義だけから伝わる遅延の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_the_reaching_definition_of_a_reassigned_delegate_parameter()
    {
        var diagnostics = await RunConsumer(ReassignedSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(Rebind(() => TimeSpan.FromSeconds(1), deadline, clock)(), token)",
            "Task.Delay(Maybe(() => deadline.Remaining(clock), flag)(), token)",
            "Task.Delay(Snapshot(() => deadline.Remaining(clock))(), token)",
            "Task.Delay(Sometimes(() => deadline.Remaining(clock), flag), token)"
        );
    }

    /// <summary>再代入後の delegate の呼出しによる遅延の由来の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_a_reassigned_delegate_parameter_invoked_in_place()
    {
        var diagnostics = await RunConsumer(InPlaceSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(Reassigned(() => TimeSpan.FromSeconds(1), deadline, clock), token)"
        );
    }
}
