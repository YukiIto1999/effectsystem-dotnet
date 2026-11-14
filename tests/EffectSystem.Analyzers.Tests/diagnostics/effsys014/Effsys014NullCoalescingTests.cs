using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>左辺が null かどうかを証明できる <c>??</c> が右辺を評価する経路だけの遅延の由来</summary>
public sealed class Effsys014NullCoalescingTests
{
    /// <summary>右辺が評価されない入口群と、右辺が評価され得る入口群と、delegate と nullable な値のそれぞれの左辺を持つ形</summary>
    private const string CoalescingSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Present(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                return Task.Delay((source ?? (() => deadline.Remaining(clock)))(), token);
            }

            internal static Task Null(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = null;
                return Task.Delay((source ?? (() => deadline.Remaining(clock)))(), token);
            }

            internal static Task Mixed(Deadline deadline, TimeProvider clock, bool flag, CancellationToken token)
            {
                Func<TimeSpan>? source = flag ? () => TimeSpan.FromSeconds(5) : null;
                return Task.Delay((source ?? (() => deadline.Remaining(clock)))(), token);
            }

            internal static Task Unknown(Deadline deadline, TimeProvider clock, Func<TimeSpan>? source, CancellationToken token) =>
                Task.Delay((source ?? (() => deadline.Remaining(clock)))(), token);

            internal static Task Captured(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                void Drop() => source = null;
                Drop();
                return Task.Delay((source ?? (() => deadline.Remaining(clock)))(), token);
            }

            internal static async Task ScalarPresent(Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                TimeSpan? pending = own;
                await Task.Delay(pending ?? deadline.Remaining(clock), token);
            }

            internal static async Task ScalarNull(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                TimeSpan? pending = null;
                await Task.Delay(pending ?? deadline.Remaining(clock), token);
            }
        }
        """;

    /// <summary>左辺が null でないと証明できる <c>??</c> の右辺は評価されず、null と証明できるか証明できない左辺の右辺は評価される判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_evaluates_the_null_coalescing_right_side_only_when_the_left_may_be_null()
    {
        var diagnostics = await RunConsumer(CoalescingSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS014",
            ("Null", "Task.Delay((source ?? (() => deadline.Remaining(clock)))(), token)"),
            ("Mixed", "Task.Delay((source ?? (() => deadline.Remaining(clock)))(), token)"),
            ("Unknown", "Task.Delay((source ?? (() => deadline.Remaining(clock)))(), token)"),
            ("Captured", "Task.Delay((source ?? (() => deadline.Remaining(clock)))(), token)"),
            ("ScalarNull", "Task.Delay(pending ?? deadline.Remaining(clock), token)")
        );
    }
}
