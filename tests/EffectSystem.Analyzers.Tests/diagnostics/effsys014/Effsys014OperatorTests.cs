using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>source の演算子と変換が Roslyn の選んだ method として運ぶ Deadline 由来の遅延の追跡</summary>
public sealed class Effsys014OperatorTests
{
    /// <summary>Deadline 由来の遅延を返す演算子と変換と遅延を timeout へ渡す演算子を使う hop 群と期限と無関係な呼出し</summary>
    private const string OperatorSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal readonly struct Window
        {
            internal Deadline Source { get; init; }

            public static TimeSpan operator -(Window window, Deadline deadline) =>
                deadline.Remaining(TimeProvider.System);

            public static TimeSpan operator +(Window window, TimeSpan extra) => TimeSpan.FromSeconds(5);

            public static implicit operator TimeSpan(Window window) => window.Source.Remaining(TimeProvider.System);
        }

        internal readonly struct Waiter
        {
            public static Task operator +(Waiter waiter, TimeSpan delay) => Task.Delay(delay);

            public static Task operator -(Waiter waiter, TimeSpan delay) => Task.Delay(TimeSpan.FromSeconds(1));
        }

        internal static class Gateway
        {
            internal static Task ProducedByOperator(Window window, Deadline deadline, CancellationToken token) =>
                Task.Delay(window - deadline, token);

            internal static Task ProducedByConversion(Window window, CancellationToken token) =>
                Task.Delay(window, token);

            internal static Task FrameworkArithmetic(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(deadline.Remaining(clock) - TimeSpan.FromSeconds(1), token);

            internal static Task ConsumedByOperator(Waiter waiter, Deadline deadline, TimeProvider clock) =>
                waiter + deadline.Remaining(clock);

            internal static Task IgnoredOperand(
                Window window, Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(window + deadline.Remaining(clock), token);

            internal static Task IgnoredByOperator(Waiter waiter, Deadline deadline, TimeProvider clock) =>
                waiter - deadline.Remaining(clock);

            internal static Task IndependentArithmetic(CancellationToken token) =>
                Task.Delay(TimeSpan.FromSeconds(1) * 2, token);

            internal static Task IndependentConsumed(Waiter waiter) =>
                waiter + TimeSpan.FromSeconds(1);
        }
        """;

    /// <summary>演算子の method の戻り値と引数の流れによる遅延の産出と消費と framework の値演算の保持</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_the_method_roslyn_selects_for_operators_and_conversions()
    {
        var diagnostics = await RunConsumer(OperatorSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(window - deadline, token)",
            "Task.Delay(window, token)",
            "Task.Delay(deadline.Remaining(clock) - TimeSpan.FromSeconds(1), token)",
            "waiter + deadline.Remaining(clock)"
        );
    }
}
