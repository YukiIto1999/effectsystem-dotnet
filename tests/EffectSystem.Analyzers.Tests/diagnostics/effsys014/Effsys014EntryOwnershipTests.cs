using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>timeout を作る実際の Deadline を入口が自分で作った真偽による境界の例外の判定</summary>
public sealed class Effsys014EntryOwnershipTests
{
    /// <summary>呼出し元から受け取った Deadline を保持する Composition の型と無関係な Deadline を作る入口群と自分の Deadline を使う入口群</summary>
    private const string OwnershipSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Composition;

        internal sealed class Pump(Deadline incoming)
        {
            private readonly Deadline _incoming = incoming;

            internal async Task Unrelated(TimeProvider clock, CancellationToken token)
            {
                var unused = Deadline.FromBudget(clock, TimeSpan.FromSeconds(30));
                await Task.Delay(_incoming.Remaining(clock), token);
                _ = unused;
            }

            internal async Task Copied(TimeProvider clock, CancellationToken token)
            {
                var copy = new Deadline(_incoming.At);
                await Task.Delay(copy.Remaining(clock), token);
            }

            internal async Task Budgeted(TimeProvider clock, CancellationToken token)
            {
                var derived = Deadline.FromBudget(clock, _incoming.Remaining(clock));
                await Task.Delay(derived.Remaining(clock), token);
            }

            internal async Task OwnAlias(TimeProvider clock, CancellationToken token)
            {
                var own = Deadline.FromBudget(clock, TimeSpan.FromSeconds(30));
                var alias = own;
                await Task.Delay(alias.Remaining(clock), token);
            }
        }
        """;

    /// <summary>別の Deadline の生成が受け取った Deadline から作る timeout の所有を証明しない判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_requires_the_entry_to_own_the_deadline_that_produces_the_timeout()
    {
        var diagnostics = await RunConsumer(OwnershipSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(_incoming.Remaining(clock), token)",
            "Task.Delay(copy.Remaining(clock), token)",
            "Task.Delay(derived.Remaining(clock), token)"
        );
    }
}
