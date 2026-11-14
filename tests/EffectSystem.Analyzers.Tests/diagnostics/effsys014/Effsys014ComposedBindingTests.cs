using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>複数の helper を経ても選ばれた callback の結果だけを辿る期限由来の遅延</summary>
public sealed class Effsys014ComposedBindingTests
{
    /// <summary>入力を捨てる callback と helper が作る callback と選択された結果と再帰を複数の helper を経て高階 callback へ渡す hop 群</summary>
    private const string ComposedSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;
        using Mapper = System.Func<System.Func<System.TimeSpan, System.TimeSpan>, System.TimeSpan, System.TimeSpan>;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task ComposedDropped(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Mapper apply = (map, value) => map(value);
                return Task.Delay(Outer(apply, _ => TimeSpan.FromSeconds(1), deadline.Remaining(clock)), token);
            }

            internal static Task LiteralKept(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Mapper apply = (map, value) => map(value);
                return Task.Delay(KeepOuter(apply, deadline.Remaining(clock)), token);
            }

            internal static Task LiteralDropped(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Mapper apply = (map, value) => map(value);
                return Task.Delay(DropOuter(apply, deadline.Remaining(clock)), token);
            }

            internal static Task FirstChosen(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Mapper apply = (map, value) => map(value);
                return Task.Delay(Wrap(apply, (first, second) => first, span => span, _ => TimeSpan.FromSeconds(1), deadline.Remaining(clock)), token);
            }

            internal static Task SecondChosen(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Mapper apply = (map, value) => map(value);
                return Task.Delay(Wrap(apply, (first, second) => second, span => span, _ => TimeSpan.FromSeconds(1), deadline.Remaining(clock)), token);
            }

            internal static Task Recursive(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Mapper apply = (map, value) => map(value);
                return Task.Delay(Spin(apply, span => span, deadline.Remaining(clock), 2), token);
            }

            private static TimeSpan Outer(Mapper run, Func<TimeSpan, TimeSpan> map, TimeSpan input) => Middle(run, map, input);

            private static TimeSpan Middle(Mapper run, Func<TimeSpan, TimeSpan> map, TimeSpan input) => Inner(run, map, input);

            private static TimeSpan Inner(Mapper run, Func<TimeSpan, TimeSpan> map, TimeSpan input) => run(map, input);

            private static TimeSpan KeepOuter(Mapper run, TimeSpan input) => KeepInner(run, input);

            private static TimeSpan KeepInner(Mapper run, TimeSpan input) => run(item => item, input);

            private static TimeSpan DropOuter(Mapper run, TimeSpan input) => DropInner(run, input);

            private static TimeSpan DropInner(Mapper run, TimeSpan input) => run(item => TimeSpan.FromSeconds(1), input);

            private static TimeSpan Wrap(
                Mapper run,
                Func<TimeSpan, TimeSpan, TimeSpan> choose,
                Func<TimeSpan, TimeSpan> first,
                Func<TimeSpan, TimeSpan> second,
                TimeSpan input) => Both(run, choose, first, second, input);

            private static TimeSpan Both(
                Mapper run,
                Func<TimeSpan, TimeSpan, TimeSpan> choose,
                Func<TimeSpan, TimeSpan> first,
                Func<TimeSpan, TimeSpan> second,
                TimeSpan input) => choose(run(first, input), run(second, input));

            private static TimeSpan Spin(Mapper run, Func<TimeSpan, TimeSpan> map, TimeSpan input, int depth) =>
                depth == 0 ? run(map, input) : Spin(run, map, input, depth - 1);
        }
        """;

    /// <summary>三段の helper を経て捨てられた入力と helper が作る callback と選ばれた結果と再帰が結果へ届くかの判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_binds_callbacks_through_nested_helper_layers_per_selected_result()
    {
        var diagnostics = await RunConsumer(ComposedSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(KeepOuter(apply, deadline.Remaining(clock)), token)",
            "Task.Delay(Wrap(apply, (first, second) => first, span => span, _ => TimeSpan.FromSeconds(1), deadline.Remaining(clock)), token)",
            "Task.Delay(Spin(apply, span => span, deadline.Remaining(clock), 2), token)"
        );
    }
}
