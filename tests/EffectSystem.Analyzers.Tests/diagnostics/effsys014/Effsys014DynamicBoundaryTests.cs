using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>実行時に呼出し先が決まる dynamic 操作を持つ入口への Run を呼ばない境界の例外の不付与</summary>
public sealed class Effsys014DynamicBoundaryTests
{
    /// <summary>自分の Deadline と CancellationTokenSource を作った後に dynamic 操作へ進む Composition 入口群</summary>
    private const string DynamicSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Composition;

        internal sealed class Target(object seed)
        {
            internal object Seed { get; } = seed;
        }

        internal static class Host
        {
            internal static async Task ViaDynamicMember(dynamic dispatcher, TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                await dispatcher.Execute(source.Token);
            }

            internal static async Task ViaDynamicDelegate(dynamic callback, TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                await callback(source.Token);
            }

            internal static void ViaDynamicCreation(dynamic argument, TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                _ = new Target(argument);
            }

            internal static void ViaDynamicIndexer(dynamic table, TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                _ = table[0];
            }
        }
        """;

    /// <summary>dynamic の呼出し・delegate 呼出し・構築・indexer 参照のいずれも Run へ到達しないと証明できない判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_withholds_the_boundary_exception_across_dynamic_operations()
    {
        var diagnostics = await RunConsumer(DynamicSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock))",
            "new CancellationTokenSource(deadline.Remaining(clock))",
            "new CancellationTokenSource(deadline.Remaining(clock))",
            "new CancellationTokenSource(deadline.Remaining(clock))"
        );
    }
}
