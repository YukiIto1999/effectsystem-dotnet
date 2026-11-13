using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>source で見える factory へ渡した Deadline の出所を引き継ぐ境界の例外の判定</summary>
public sealed class Effsys014FactoryOwnershipTests
{
    /// <summary>自分の Deadline を factory へ渡す外側の入口群と受け取った Deadline か共有の Deadline を factory へ渡す入口</summary>
    private const string BoundaryFactorySource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Composition;

        internal static class Host
        {
            private static readonly Deadline Shared = default;

            internal static async Task OwnDeadline(TimeProvider clock, CancellationToken token)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                await Task.Delay(RemainingOf(deadline)(clock), token);
            }

            internal static async Task OwnForwarded(TimeProvider clock, CancellationToken token)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                await Task.Delay(Pass(deadline.Remaining)(clock), token);
            }

            internal static async Task OwnCaptured(TimeProvider clock, CancellationToken token)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                await Task.Delay(Capture(deadline)(clock), token);
            }

            internal static async Task Received(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                await Task.Delay(RemainingOf(deadline)(clock), token);

            internal static async Task Borrowed(TimeProvider clock, CancellationToken token) =>
                await Task.Delay(RemainingOf(Shared)(clock), token);

            private static Func<TimeProvider, TimeSpan> RemainingOf(Deadline deadline) => deadline.Remaining;

            private static Func<TimeProvider, TimeSpan> Capture(Deadline deadline) => clock => deadline.Remaining(clock);

            private static Func<TimeProvider, TimeSpan> Pass(Func<TimeProvider, TimeSpan> source) => source;
        }
        """;

    /// <summary>factory へ渡した Deadline の出所を factory が返す delegate の結果へ引き継ぐ境界の例外の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_keeps_the_entry_ownership_of_a_deadline_given_to_a_source_factory()
    {
        var diagnostics = await RunConsumer(BoundaryFactorySource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(RemainingOf(deadline)(clock), token)",
            "Task.Delay(RemainingOf(Shared)(clock), token)"
        );
    }
}
