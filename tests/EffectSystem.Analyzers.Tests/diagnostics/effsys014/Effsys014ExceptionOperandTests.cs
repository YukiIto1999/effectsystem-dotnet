using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>失敗する評価の operand で代入した遅延が catch へ届く経路</summary>
public sealed class Effsys014ExceptionOperandTests
{
    /// <summary>失敗する呼出しと構築の operand で代入した遅延が return を挟んで catch の後へ届く入口群</summary>
    private const string ThrowingOperandSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static async Task Invoked(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var invoked = TimeSpan.Zero;
                try
                {
                    Fail(invoked = deadline.Remaining(clock));
                    return;
                }
                catch (InvalidOperationException)
                {
                }
                await Task.Delay(invoked, token);
            }

            internal static async Task Constructed(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var constructed = TimeSpan.Zero;
                try
                {
                    _ = new Failing(constructed = deadline.Remaining(clock));
                    return;
                }
                catch (InvalidOperationException)
                {
                }
                await Task.Delay(constructed, token);
            }

            internal static async Task Nested(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var nested = TimeSpan.Zero;
                try
                {
                    try
                    {
                        Fail(nested = deadline.Remaining(clock));
                        return;
                    }
                    finally
                    {
                        Release();
                    }
                }
                catch (InvalidOperationException)
                {
                }
                await Task.Delay(nested, token);
            }

            private static void Fail(TimeSpan value) => throw new InvalidOperationException();
            private static void Release() { }
        }

        internal sealed class Failing
        {
            internal Failing(TimeSpan value) => throw new InvalidOperationException();
        }
        """;

    /// <summary>遅延が失敗する評価の operand と無関係か、評価の後の代入か、handler の上書きで置き換わる入口群</summary>
    private const string UnrelatedDelaySource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static async Task Independent(Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                var delay = own;
                try
                {
                    Fail(deadline.Remaining(clock));
                    return;
                }
                catch (InvalidOperationException)
                {
                }
                await Task.Delay(delay, token);
            }

            internal static async Task AfterCall(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var delay = TimeSpan.Zero;
                try
                {
                    Fail(TimeSpan.Zero);
                    delay = deadline.Remaining(clock);
                    return;
                }
                catch (InvalidOperationException)
                {
                }
                await Task.Delay(delay, token);
            }

            internal static async Task Replaced(Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                var delay = TimeSpan.Zero;
                try
                {
                    Fail(delay = deadline.Remaining(clock));
                    return;
                }
                catch (InvalidOperationException)
                {
                    delay = own;
                }
                await Task.Delay(delay, token);
            }

            private static void Fail(TimeSpan value) => throw new InvalidOperationException();
        }
        """;

    /// <summary>失敗する呼出しと構築の operand で代入した遅延が finally を経て catch の後の待機へ届く診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_tracks_deadlines_assigned_in_operands_of_throwing_evaluations()
    {
        var diagnostics = await RunConsumer(ThrowingOperandSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(invoked, token)",
            "Task.Delay(constructed, token)",
            "Task.Delay(nested, token)"
        );
    }

    /// <summary>operand と無関係な遅延と評価の後の代入と handler の上書きに対する診断の非発火</summary>
    /// <returns>診断数の比較完了</returns>
    [Test]
    public async Task Effsys014_ignores_delays_that_do_not_come_from_throwing_operands()
    {
        var diagnostics = await RunConsumer(UnrelatedDelaySource);

        await AssertSites(diagnostics, "EFFSYS014");
    }
}
