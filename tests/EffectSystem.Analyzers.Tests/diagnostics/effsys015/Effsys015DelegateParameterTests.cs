using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>helper が呼ぶ delegate 引数が返す Deadline の同一性の追跡</summary>
public sealed class Effsys015DelegateParameterTests
{
    /// <summary>delegate 引数の結果を下流の Deadline へ渡す helper と、それを受け取った Deadline で呼ぶ hop 群</summary>
    private const string DelegateSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Replaced(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Forward(() => Deadline.FromBudget(clock, TimeSpan.FromSeconds(1)), token);

            internal static Task Rebuilt(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Rebuild(deadline.Remaining, clock, token);

            internal static Task ReturnedReplacement(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Next(Choose(() => Deadline.FromBudget(clock, TimeSpan.FromSeconds(1))), token);

            internal static Task Same(Deadline deadline, CancellationToken token) =>
                Forward(() => deadline, token);

            internal static Task ReturnedSame(Deadline deadline, CancellationToken token) =>
                Next(Choose(() => deadline), token);

            internal static Task Fresh(TimeProvider clock, CancellationToken token) =>
                Forward(() => Deadline.FromBudget(clock, TimeSpan.FromSeconds(1)), token);

            private static Task Forward(Func<Deadline> source, CancellationToken token) =>
                Next(source(), token);

            private static Task Rebuild(
                Func<TimeProvider, TimeSpan> remaining, TimeProvider clock, CancellationToken token) =>
                Next(Deadline.FromBudget(clock, remaining(clock)), token);

            private static Deadline Choose(Func<Deadline> source) => source();

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>delegate 引数が返す別の Deadline と、受け取った Deadline そのものの区別</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_separates_a_replacement_from_the_incoming_deadline_through_a_delegate_parameter()
    {
        var diagnostics = await RunConsumer(DelegateSource);

        await AssertSites(
            diagnostics,
            "EFFSYS015",
            "Forward(() => Deadline.FromBudget(clock, TimeSpan.FromSeconds(1)), token)",
            "Rebuild(deadline.Remaining, clock, token)",
            "Choose(() => Deadline.FromBudget(clock, TimeSpan.FromSeconds(1)))"
        );
    }
}
