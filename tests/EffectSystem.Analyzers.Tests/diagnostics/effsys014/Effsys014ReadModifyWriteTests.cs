using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>property の読取りと書込みと増減の演算子が暗黙に呼ぶ Run の判定</summary>
public sealed class Effsys014ReadModifyWriteTests
{
    /// <summary>暗黙に実行する accessor と演算子だけで Run への到達が変わる入口群</summary>
    private const string UpdateSource =
        TriggerFixture.Prelude
        + """

            internal struct Counter
            {
                public static Counter operator ++(Counter value) { Trigger.Fire(); return value; }
            }
            internal static class Host
            {
                private static int RunningGetter { get { Trigger.Fire(); return 0; } set { } }
                private static int RunningSetter { get => 0; set => Trigger.Fire(); }
                private static string? RunningNullableGetter { get { Trigger.Fire(); return null; } set { } }
                private static int _storage;
                private static ref int RunningReference { get { Trigger.Fire(); return ref _storage; } }
                internal static void Compound(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    RunningGetter += 1;
                }
                internal static void Coalesce(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    RunningNullableGetter ??= "value";
                }
                internal static void Increment(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    RunningSetter++;
                }
                internal static void Operator(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    var counter = default(Counter);
                    counter++;
                }
                internal static void WriteOnly(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 6);
                    RunningGetter = 1;
                }
                internal static void ReadOnly(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 7);
                    _ = RunningSetter;
                }
                internal static void RefWrite(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 8);
                    RunningReference = 1;
                }
                internal static void Deconstruct(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 9);
                    (RunningSetter, _) = (1, 2);
                }
            }
            """;

    /// <summary>複合代入と条件付き代入と増減で使う全ての accessor と演算子の追跡</summary>
    /// <returns>実行する getter・setter・演算子のどれかが Run へ届く入口だけの診断の確認完了</returns>
    [Test]
    public async Task Effsys014_checks_every_call_performed_by_read_modify_write()
    {
        var diagnostics = await RunConsumer(UpdateSource);
        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 2)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 3)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 4)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 5)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 8)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 9)"
        );
    }
}
