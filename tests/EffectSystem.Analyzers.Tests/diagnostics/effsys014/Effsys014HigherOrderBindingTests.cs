using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>callback が受け取る callback の呼出し先を実引数の式から束縛して追跡する期限由来の遅延</summary>
public sealed class Effsys014HigherOrderBindingTests
{
    /// <summary>入力を返す callback と捨てる callback を直接と helper と捕捉と型引数を経て高階 callback へ渡す hop 群</summary>
    private const string SelectionSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Dropped(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<Func<TimeSpan, TimeSpan>, TimeSpan, TimeSpan> apply = (map, value) => map(value);
                return Task.Delay(apply(_ => TimeSpan.FromSeconds(1), deadline.Remaining(clock)), token);
            }

            internal static Task Captured(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan, TimeSpan> keep = span => span;
                Func<Func<TimeSpan, TimeSpan>, TimeSpan, TimeSpan> apply = (map, value) => map(value);
                Func<TimeSpan, TimeSpan> run = value => apply(keep, value);
                return Task.Delay(run(deadline.Remaining(clock)), token);
            }

            internal static Task RelayedKept(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Relay((map, value) => map(value), span => span, deadline.Remaining(clock)), token);

            internal static Task RelayedDropped(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Relay((map, value) => map(value), _ => TimeSpan.FromSeconds(1), deadline.Remaining(clock)), token);

            internal static Task GenericKept(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Pass<TimeSpan>((map, value) => map(value), span => span, deadline.Remaining(clock)), token);

            internal static Task Unknown(
                Deadline deadline, TimeProvider clock, Func<TimeSpan, TimeSpan> unknownMap, CancellationToken token) =>
                Task.Delay(Relay((map, value) => map(value), unknownMap, deadline.Remaining(clock)), token);

            private static TimeSpan Relay(
                Func<Func<TimeSpan, TimeSpan>, TimeSpan, TimeSpan> run,
                Func<TimeSpan, TimeSpan> map,
                TimeSpan input) => run(map, input);

            private static T Pass<T>(Func<Func<T, T>, T, T> run, Func<T, T> map, T input) => run(map, input);
        }
        """;

    /// <summary>高階 callback へ渡す前に再代入した callback 引数の到達する定義だけを辿る hop 群</summary>
    private const string ReassignedSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Replaced(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Replace((map, value) => map(value), span => span, deadline.Remaining(clock)), token);

            internal static Task Restored(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Restore((map, value) => map(value), _ => TimeSpan.FromSeconds(1), deadline.Remaining(clock)), token);

            private static TimeSpan Replace(
                Func<Func<TimeSpan, TimeSpan>, TimeSpan, TimeSpan> run,
                Func<TimeSpan, TimeSpan> map,
                TimeSpan input)
            {
                map = _ => TimeSpan.FromSeconds(1);
                return run(map, input);
            }

            private static TimeSpan Restore(
                Func<Func<TimeSpan, TimeSpan>, TimeSpan, TimeSpan> run,
                Func<TimeSpan, TimeSpan> map,
                TimeSpan input)
            {
                map = span => span;
                return run(map, input);
            }
        }
        """;

    /// <summary>同じ高階 callback の二つの呼出し箇所へ別の callback を束縛して選ばれた結果だけを辿る hop 群</summary>
    private const string CorrelationSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task FirstChosen(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Both((map, value) => map(value), (first, second) => first, span => span, _ => TimeSpan.FromSeconds(1), deadline.Remaining(clock)), token);

            internal static Task SecondChosen(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Both((map, value) => map(value), (first, second) => second, span => span, _ => TimeSpan.FromSeconds(1), deadline.Remaining(clock)), token);

            private static TimeSpan Both(
                Func<Func<TimeSpan, TimeSpan>, TimeSpan, TimeSpan> run,
                Func<TimeSpan, TimeSpan, TimeSpan> choose,
                Func<TimeSpan, TimeSpan> first,
                Func<TimeSpan, TimeSpan> second,
                TimeSpan input) => choose(run(first, input), run(second, input));
        }
        """;

    /// <summary>実引数の callback が入力を返す場合だけ高階 callback の結果が期限由来となる判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_only_the_callback_that_a_callback_actually_invokes()
    {
        var diagnostics = await RunConsumer(SelectionSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(run(deadline.Remaining(clock)), token)",
            "Task.Delay(Relay((map, value) => map(value), span => span, deadline.Remaining(clock)), token)",
            "Task.Delay(Pass<TimeSpan>((map, value) => map(value), span => span, deadline.Remaining(clock)), token)",
            "Task.Delay(Relay((map, value) => map(value), unknownMap, deadline.Remaining(clock)), token)"
        );
    }

    /// <summary>再代入後に高階 callback へ渡す callback 引数の到達する定義だけからの由来の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_binds_the_reaching_definition_of_a_forwarded_callback_parameter()
    {
        var diagnostics = await RunConsumer(ReassignedSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(Restore((map, value) => map(value), _ => TimeSpan.FromSeconds(1), deadline.Remaining(clock)), token)"
        );
    }

    /// <summary>同じ高階 callback の呼出し箇所ごとに束縛した callback の結果を分離する判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_keeps_forwarded_callbacks_separate_per_call_site_of_a_higher_order_callback()
    {
        var diagnostics = await RunConsumer(CorrelationSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(Both((map, value) => map(value), (first, second) => first, span => span, _ => TimeSpan.FromSeconds(1), deadline.Remaining(clock)), token)"
        );
    }
}
