using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>代入先が null かどうかを証明できる合体代入が右辺を評価する経路だけの遅延の由来</summary>
public sealed class Effsys014CoalescingNullnessTests
{
    /// <summary>右辺が評価されない入口群と、右辺が評価され得る入口群と、delegate と nullable な値のそれぞれの代入先を直接読む形と後続の読取りの形</summary>
    private const string NullnessSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task PresentDirect(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                return Task.Delay((source ??= () => deadline.Remaining(clock))(), token);
            }

            internal static Task PresentPassed(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                return Task.Delay(Invoke(source ??= () => deadline.Remaining(clock)), token);
            }

            internal static Task PresentReturned(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Retain(deadline, clock)(), token);

            internal static Task PresentStored(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                source ??= () => deadline.Remaining(clock);
                return Task.Delay(source(), token);
            }

            internal static Task PresentBranches(Deadline deadline, TimeProvider clock, bool flag, CancellationToken token)
            {
                Func<TimeSpan>? source = flag ? () => TimeSpan.FromSeconds(5) : () => TimeSpan.FromSeconds(6);
                source ??= () => deadline.Remaining(clock);
                return Task.Delay(source(), token);
            }

            internal static Task NullStored(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = null;
                source ??= () => deadline.Remaining(clock);
                return Task.Delay(source(), token);
            }

            internal static Task MixedStored(Deadline deadline, TimeProvider clock, bool flag, CancellationToken token)
            {
                Func<TimeSpan>? source = flag ? () => TimeSpan.FromSeconds(5) : null;
                source ??= () => deadline.Remaining(clock);
                return Task.Delay(source(), token);
            }

            internal static Task UnknownStored(Deadline deadline, TimeProvider clock, Func<TimeSpan>? source, CancellationToken token)
            {
                source ??= () => deadline.Remaining(clock);
                return Task.Delay(source(), token);
            }

            internal static async Task ScalarPresentDirect(Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                TimeSpan? pending = own;
                TimeSpan? copy = pending ??= deadline.Remaining(clock);
                await Task.Delay(copy ?? TimeSpan.Zero, token);
            }

            internal static async Task ScalarPresentStored(Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                TimeSpan? pending = own;
                pending ??= deadline.Remaining(clock);
                await Task.Delay(pending ?? TimeSpan.Zero, token);
            }

            internal static async Task ScalarMixedStored(Deadline deadline, TimeProvider clock, bool flag, TimeSpan own, CancellationToken token)
            {
                TimeSpan? pending = flag ? own : null;
                pending ??= deadline.Remaining(clock);
                await Task.Delay(pending ?? TimeSpan.Zero, token);
            }

            private static TimeSpan Invoke(Func<TimeSpan> source) => source();

            private static Func<TimeSpan> Retain(Deadline deadline, TimeProvider clock)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                return source ??= () => deadline.Remaining(clock);
            }
        }
        """;

    /// <summary>代入先が null でないと証明できる経路の右辺は評価されず、null と証明できないか null と証明できる経路の右辺は評価される判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_evaluates_the_coalescing_right_side_only_when_the_target_may_be_null()
    {
        var diagnostics = await RunConsumer(NullnessSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS014",
            ("NullStored", "Task.Delay(source(), token)"),
            ("MixedStored", "Task.Delay(source(), token)"),
            ("UnknownStored", "Task.Delay(source(), token)"),
            ("ScalarMixedStored", "Task.Delay(pending ?? TimeSpan.Zero, token)")
        );
    }
}
