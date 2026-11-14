using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>評価されない <c>??</c> と合体代入の右辺へ入れ子に書いた Run を起動する匿名関数が Run の証明へ入らない境界</summary>
public sealed class Effsys014CoalescingDelegateSkippedTests
{
    /// <summary>自分で作った Deadline から timeout を作る入口が、null でない delegate を持つ左辺の右辺へ Run を起動する匿名関数を書く入口群と、右辺が評価され得る入口群と、どの右辺にも属さず呼ばれない匿名関数を持つ入口</summary>
    private const string SkippedSource =
        TriggerFixture.Prelude
        + """

            internal static class Host
            {
                internal static void DeadAssignment(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    Func<int>? callback = () => 42;
                    _ = (callback ??= () => { Trigger.Fire(); return 1; })();
                }

                internal static void DeadStored(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    Func<int>? callback = () => 42;
                    callback ??= () => { Trigger.Fire(); return 1; };
                    _ = callback();
                }

                internal static void DeadCoalesce(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    Func<int>? callback = () => 42;
                    _ = (callback ?? (() => { Trigger.Fire(); return 1; }))();
                }

                internal static void LiveStored(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    Func<int>? callback = null;
                    callback ??= () => { Trigger.Fire(); return 1; };
                    _ = callback();
                }

                internal static void LiveMixed(TimeProvider clock, bool flag)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 6);
                    Func<int>? callback = flag ? () => 1 : null;
                    callback ??= () => { Trigger.Fire(); return 1; };
                    _ = callback();
                }

                internal static void LiveCoalesce(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 7);
                    Func<int>? callback = null;
                    _ = (callback ?? (() => { Trigger.Fire(); return 1; }))();
                }

                internal static void UnusedLambda(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 8);
                    Func<int> unused = () => { Trigger.Fire(); return 1; };
                    _ = unused;
                }
            }
            """;

    /// <summary>左辺が null でないと証明できる右辺の匿名関数だけを Run の証明から除き、評価され得る右辺の匿名関数と他の入れ子の関数は全て実行される扱いを保つ判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_excludes_only_the_unevaluated_right_side_from_the_run_freedom_proof()
    {
        var diagnostics = await RunConsumer(SkippedSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS014",
            ("LiveStored", "new CancellationTokenSource(deadline.Remaining(clock) / 5)"),
            ("LiveMixed", "new CancellationTokenSource(deadline.Remaining(clock) / 6)"),
            ("LiveCoalesce", "new CancellationTokenSource(deadline.Remaining(clock) / 7)"),
            ("UnusedLambda", "new CancellationTokenSource(deadline.Remaining(clock) / 8)")
        );
    }
}
