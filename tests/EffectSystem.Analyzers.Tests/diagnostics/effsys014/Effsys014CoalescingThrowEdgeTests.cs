using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>評価されない <c>??</c> と合体代入の右辺の throw が catch へ渡す例外の経路</summary>
public sealed class Effsys014CoalescingThrowEdgeTests
{
    /// <summary>try の中で独立した delegate を Deadline 由来の delegate へ置き換えた後に、右辺で必ず throw する合体代入と <c>??</c> を同じ変数と他の変数の左辺で書き、catch で読む入口群</summary>
    private const string ThrowSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task SkippedThrow(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                try
                {
                    source = () => deadline.Remaining(clock);
                    source ??= ((Func<TimeSpan>?)null ?? throw new InvalidOperationException());
                }
                catch (InvalidOperationException)
                {
                    return Task.Delay(source(), token);
                }

                return Task.CompletedTask;
            }

            internal static Task OtherSkippedThrow(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? gate = () => TimeSpan.FromSeconds(1);
                Func<TimeSpan> source = () => TimeSpan.FromSeconds(5);
                try
                {
                    source = () => deadline.Remaining(clock);
                    gate ??= ((Func<TimeSpan>?)null ?? throw new InvalidOperationException());
                }
                catch (InvalidOperationException)
                {
                    return Task.Delay(source(), token);
                }

                return Task.CompletedTask;
            }

            internal static Task OtherLiveThrow(Deadline deadline, TimeProvider clock, Func<TimeSpan>? gate, CancellationToken token)
            {
                Func<TimeSpan> source = () => TimeSpan.FromSeconds(5);
                try
                {
                    source = () => deadline.Remaining(clock);
                    gate ??= ((Func<TimeSpan>?)null ?? throw new InvalidOperationException());
                }
                catch (InvalidOperationException)
                {
                    return Task.Delay(source(), token);
                }

                return Task.CompletedTask;
            }

            internal static Task SkippedCoalesceThrow(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                try
                {
                    source = () => deadline.Remaining(clock);
                    source = source ?? throw new InvalidOperationException();
                }
                catch (InvalidOperationException)
                {
                    return Task.Delay(source(), token);
                }

                return Task.CompletedTask;
            }

            internal static Task OtherSkippedCoalesceThrow(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? gate = () => TimeSpan.FromSeconds(1);
                Func<TimeSpan> source = () => TimeSpan.FromSeconds(5);
                try
                {
                    source = () => deadline.Remaining(clock);
                    gate = gate ?? throw new InvalidOperationException();
                }
                catch (InvalidOperationException)
                {
                    return Task.Delay(source(), token);
                }

                return Task.CompletedTask;
            }

            internal static Task OtherLiveCoalesceThrow(Deadline deadline, TimeProvider clock, Func<TimeSpan>? gate, CancellationToken token)
            {
                Func<TimeSpan> source = () => TimeSpan.FromSeconds(5);
                try
                {
                    source = () => deadline.Remaining(clock);
                    gate = gate ?? throw new InvalidOperationException();
                }
                catch (InvalidOperationException)
                {
                    return Task.Delay(source(), token);
                }

                return Task.CompletedTask;
            }
        }
        """;

    /// <summary>左辺が null でないと証明できる右辺の throw は catch へ値を渡さず、左辺が追跡できないか null かもしれない変数の右辺の throw だけが catch へ値を渡す判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_passes_a_throw_edge_to_a_catch_only_from_an_evaluated_right_side()
    {
        var diagnostics = await RunConsumer(ThrowSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS014",
            ("OtherLiveThrow", "Task.Delay(source(), token)"),
            ("OtherLiveCoalesceThrow", "Task.Delay(source(), token)")
        );
    }
}
