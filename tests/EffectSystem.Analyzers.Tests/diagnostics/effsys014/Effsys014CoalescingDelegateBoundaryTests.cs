using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>合体代入の式として呼ぶ delegate が Run へ到達しない証明に使う呼出し先</summary>
public sealed class Effsys014CoalescingDelegateBoundaryTests
{
    /// <summary>自分で作った Deadline から timeout を作る入口が、合体代入の式として呼ぶか合体代入の後に読んで呼ぶ delegate の hop 群で、Run を起動する callback を別の method の method group にして、入口の本体の入れ子の関数の扱いと分けて delegate の解決だけで証明が決まる形</summary>
    private const string BoundarySource =
        TriggerFixture.Prelude
        + """

            internal static class Host
            {
                private static Func<int>? _running;
                private static Func<int>? _clean;

                internal static void Store() => _running = () => { Trigger.Fire(); return 1; };

                private static int Running()
                {
                    Trigger.Fire();
                    return 1;
                }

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

                internal static void Stored(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    Func<int>? callback = null;
                    callback ??= () => 42;
                    _ = callback();
                }

                internal static void Mixed(TimeProvider clock, bool flag)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 6);
                    Func<int>? callback = flag ? () => 1 : null;
                    callback ??= () => 42;
                    _ = callback();
                }

                internal static void Present(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 7);
                    Func<int>? callback = () => 42;
                    _ = (callback ??= Running)();
                }

                internal static void PresentStored(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 8);
                    Func<int>? callback = () => 42;
                    callback ??= Running;
                    _ = callback();
                }

                internal static void Replaced(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 9);
                    Func<int>? callback = null;
                    callback ??= Running;
                    _ = callback();
                }

                internal static void MixedReplaced(TimeProvider clock, bool flag)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 10);
                    Func<int>? callback = flag ? () => 1 : null;
                    callback ??= Running;
                    _ = callback();
                }

                internal static void Unknown(TimeProvider clock, Func<int>? callback)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 11);
                    _ = (callback ??= () => 42)();
                }
            }
            """;

    /// <summary>評価され得る全ての代替が Run へ届かなければ入口を免除し、届くか代入先の null の有無を証明できなければ免除しない判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_proves_run_freedom_of_every_evaluated_coalescing_assignment_delegate()
    {
        var diagnostics = await RunConsumer(BoundarySource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS014",
            ("Existing", "new CancellationTokenSource(deadline.Remaining(clock) / 3)"),
            ("Replaced", "new CancellationTokenSource(deadline.Remaining(clock) / 9)"),
            ("MixedReplaced", "new CancellationTokenSource(deadline.Remaining(clock) / 10)"),
            ("Unknown", "new CancellationTokenSource(deadline.Remaining(clock) / 11)")
        );
    }
}
