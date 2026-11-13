using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>資源の実行時型に基づく CancellationTokenSource の解放の判定</summary>
public sealed class Effsys014ResourceReceiverTests
{
    /// <summary>資源の実行時型と Dispose の Run 到達が異なる Composition 入口群</summary>
    private const string ReceiverSource =
        TriggerFixture.Prelude
        + """


            internal sealed class RunningSource : CancellationTokenSource
            {
                public RunningSource()
                {
                }

                protected override void Dispose(bool disposing)
                {
                    Trigger.Fire();
                    base.Dispose(disposing);
                }
            }

            internal static class Host
            {
                internal static void ViaParameterExpression(CancellationTokenSource other, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var own = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    using (other)
                    {
                    }
                }

                internal static void ViaParameterDeclaration(CancellationTokenSource other, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var own = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    using var alias = other;
                }

                internal static void ViaDerivedNew(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var own = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    using var derived = new RunningSource();
                }

                internal static void ViaExactNewExpression(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var own = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    using (new CancellationTokenSource())
                    {
                    }
                }

                internal static void ViaExactTargetTypedNew(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var own = new CancellationTokenSource(deadline.Remaining(clock) / 6);
                    using CancellationTokenSource owned = new();
                }
            }
            """;

    /// <summary>framework 自身の CancellationTokenSource と確定できる資源だけの解放の非到達の証明</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_proves_resource_disposal_only_when_the_runtime_type_is_the_framework_type_itself()
    {
        var diagnostics = await RunConsumer(ReceiverSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 2)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 3)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 4)"
        );
    }
}
