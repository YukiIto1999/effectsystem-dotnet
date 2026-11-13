using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>callback に渡した実引数の使用に基づく Deadline 由来の伝播の判定</summary>
public sealed class Effsys014DelegateArgumentTests
{
    /// <summary>入力を捨てる callback と転送する callback を helper 経由で呼ぶ hop 群</summary>
    private const string ArgumentSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Ignored(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Wait(_ => TimeSpan.FromSeconds(1), deadline.Remaining(clock), token);

            internal static Task IgnoredByMethodGroup(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Wait(Limit, deadline.Remaining(clock), token);

            internal static Task IgnoredThroughRelay(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Relay(_ => TimeSpan.FromSeconds(1), deadline.Remaining(clock), token);

            internal static Task FirstOfTwo(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                WaitPair((first, second) => first, TimeSpan.FromSeconds(1), deadline.Remaining(clock), token);

            internal static Task Passed(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Wait(span => span, deadline.Remaining(clock), token);

            internal static Task PassedByMethodGroup(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Wait(Keep, deadline.Remaining(clock), token);

            internal static Task Scaled(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Wait(span => span / 2, deadline.Remaining(clock), token);

            internal static Task PassedThroughRelay(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Relay(span => span, deadline.Remaining(clock), token);

            internal static Task Captured(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Wait(_ => deadline.Remaining(clock), TimeSpan.FromSeconds(1), token);

            internal static Task SecondOfTwo(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                WaitPair((first, second) => second, TimeSpan.FromSeconds(1), deadline.Remaining(clock), token);

            private static Task Wait(Func<TimeSpan, TimeSpan> shape, TimeSpan raw, CancellationToken token) =>
                Task.Delay(shape(raw), token);

            private static Task Relay(Func<TimeSpan, TimeSpan> shape, TimeSpan raw, CancellationToken token) =>
                Wait(shape, raw, token);

            private static Task WaitPair(
                Func<TimeSpan, TimeSpan, TimeSpan> shape, TimeSpan first, TimeSpan second, CancellationToken token) =>
                Task.Delay(shape(first, second), token);

            private static TimeSpan Limit(TimeSpan span) => TimeSpan.FromSeconds(1);

            private static TimeSpan Keep(TimeSpan span) => span;
        }
        """;

    /// <summary>callback が使用する実引数だけから timeout へ伝わる由来の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_binds_the_actual_arguments_of_a_callback_invoked_by_a_helper()
    {
        var diagnostics = await RunConsumer(ArgumentSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Wait(span => span, deadline.Remaining(clock), token)",
            "Wait(Keep, deadline.Remaining(clock), token)",
            "Wait(span => span / 2, deadline.Remaining(clock), token)",
            "Relay(span => span, deadline.Remaining(clock), token)",
            "Wait(_ => deadline.Remaining(clock), TimeSpan.FromSeconds(1), token)",
            "WaitPair((first, second) => second, TimeSpan.FromSeconds(1), deadline.Remaining(clock), token)"
        );
    }
}
