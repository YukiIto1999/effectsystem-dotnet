using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>合体代入の式として呼ぶ delegate が Run へ到達しない証明に使う呼出し先</summary>
public sealed class Effsys014CoalescingDelegateBoundaryTests
{
    /// <summary>自分で作った Deadline から timeout を作る入口が、合体代入の式として delegate を呼ぶ hop 群</summary>
    private const string BoundarySource =
        TriggerFixture.Prelude
        + """

            internal static class Host
            {
                private static Func<int>? _running;
                private static Func<int>? _clean;

                internal static void Store() => _running = () => { Trigger.Fire(); return 1; };

                internal static void Local(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    Func<int>? callback = null;
                    _ = (callback ??= () => 42)();
                }

                internal static void Existing(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    _ = (_running ??= () => 42)();
                }

                internal static void Fresh(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    _ = (_clean ??= () => 42)();
                }
            }
            """;

    /// <summary>null の代入先を除いた全ての代替が Run へ届かなければ入口を免除し、既存の代替が Run へ届けば免除しない判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_proves_run_freedom_of_every_present_coalescing_assignment_delegate()
    {
        var diagnostics = await RunConsumer(BoundarySource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 3)"
        );
    }
}
