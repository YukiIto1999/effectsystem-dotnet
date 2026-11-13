using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>境界の例外を持てる入口の層</summary>
public sealed class Effsys014EntryTests
{
    /// <summary>各層と global 名前空間で自分の Deadline を作って待つ入口群</summary>
    private const string LayerEntrySource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Domain
        {
            internal static class DomainEntry
            {
                internal static Task Poll(TimeProvider clock, CancellationToken token)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(30));
                    return Task.Delay(deadline.Remaining(clock), token);
                }
            }
        }

        namespace Shop.Application
        {
            internal static class ApplicationEntry
            {
                internal static Task Poll(TimeProvider clock, CancellationToken token)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(30));
                    return Task.Delay(deadline.Remaining(clock), token);
                }
            }
        }

        namespace Shop.Infrastructure
        {
            internal static class InfrastructureEntry
            {
                internal static Task Poll(TimeProvider clock, CancellationToken token)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(30));
                    return Task.Delay(deadline.Remaining(clock), token);
                }
            }
        }

        namespace Shop
        {
            internal static class Entry
            {
                internal static Task Wait(TimeProvider clock, CancellationToken token)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(30));
                    return Task.Delay(deadline.Remaining(clock), token);
                }
            }
        }

        internal static class Program
        {
            internal static Task Main(TimeProvider clock, CancellationToken token)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(30));
                return Task.Delay(deadline.Remaining(clock), token);
            }

            internal static Task Forwarded(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(deadline.Remaining(clock), token);
        }
        """;

    /// <summary>Domain、Application、Infrastructure は Run を呼ばなくても境界にならず、層名のない入口と global 入口だけが境界になる判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_makes_only_outer_entries_boundaries_and_validates_global_hosts()
    {
        var diagnostics = await RunConsumer(LayerEntrySource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(deadline.Remaining(clock), token)",
            "Task.Delay(deadline.Remaining(clock), token)",
            "Task.Delay(deadline.Remaining(clock), token)",
            "Task.Delay(deadline.Remaining(clock), token)"
        );
    }
}
