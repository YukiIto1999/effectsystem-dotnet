using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>source で見える factory が返す delegate の Deadline の同一性の追跡</summary>
public sealed class Effsys015DelegateFactoryTests
{
    /// <summary>別の Deadline を返す delegate の factory と受け取った Deadline を返す delegate の factory を使う hop 群</summary>
    private const string FactorySource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Replaced(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Next(Fresh(clock)(), token);

            internal static Task ReplacedViaAlias(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                var source = Fresh(clock);
                return Next(source(), token);
            }

            internal static Task ForwardedReplacement(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Next(Pass(() => Deadline.FromBudget(clock, TimeSpan.FromSeconds(1)))(), token);

            internal static Task Same(Deadline deadline, CancellationToken token) =>
                Next(Keep(deadline)(), token);

            internal static Task ForwardedSame(Deadline deadline, CancellationToken token) =>
                Next(Pass(() => deadline)(), token);

            internal static Task Alternatives(Deadline deadline, bool flag, CancellationToken token)
            {
                var source = flag ? Keep(deadline) : Pass(() => deadline);
                return Next(source(), token);
            }

            internal static Task Boundary(TimeProvider clock, CancellationToken token) =>
                Next(Fresh(clock)(), token);

            private static Func<Deadline> Fresh(TimeProvider clock) =>
                () => Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));

            private static Func<Deadline> Keep(Deadline deadline) => () => deadline;

            private static Func<Deadline> Pass(Func<Deadline> source) => source;

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>factory が返す delegate の別の Deadline と受け取った Deadline そのものの区別</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_separates_a_replacement_from_the_incoming_deadline_through_a_source_factory()
    {
        var diagnostics = await RunConsumer(FactorySource);

        await AssertSites(
            diagnostics,
            "EFFSYS015",
            "Fresh(clock)()",
            "source()",
            "Pass(() => Deadline.FromBudget(clock, TimeSpan.FromSeconds(1)))()"
        );
    }
}
