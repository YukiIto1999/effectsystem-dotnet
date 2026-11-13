using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>ref の別名が指す storage の変化を含む ValueTask の由来の判定</summary>
public sealed class Effsys014RefAwaitableOriginTests
{
    /// <summary>参照の別名で変わる storage と値の複写を待機する入口群</summary>
    private const string ReferenceSource =
        TriggerFixture.Prelude
        + """

            internal static class Host
            {
                private static ValueTask<bool> Alias(ValueTask<bool> opaque)
                {
                    var pending = default(ValueTask<bool>);
                    ref var alias = ref pending;
                    alias = opaque;
                    return pending;
                }
                private static ValueTask<bool> Rebound(ValueTask<bool> opaque)
                {
                    var first = default(ValueTask<bool>);
                    var second = default(ValueTask<bool>);
                    ref var alias = ref first;
                    alias = ref second;
                    alias = opaque;
                    return second;
                }
                private static ValueTask<bool> ReadonlyAlias(ValueTask<bool> opaque)
                {
                    var pending = default(ValueTask<bool>);
                    ref readonly var alias = ref pending;
                    pending = opaque;
                    return alias;
                }
                private static ValueTask<bool> Copy(ValueTask<bool> opaque)
                {
                    var pending = default(ValueTask<bool>);
                    var copy = pending;
                    pending = opaque;
                    return copy;
                }
                private static ValueTask<bool> ReadonlyView()
                {
                    var pending = default(ValueTask<bool>);
                    ref readonly var alias = ref pending;
                    _ = alias;
                    return pending;
                }
                private static ValueTask<bool> Conditional(bool chooseFirst, ValueTask<bool> opaque)
                {
                    var first = default(ValueTask<bool>);
                    var second = default(ValueTask<bool>);
                    ref var alias = ref (chooseFirst ? ref first : ref second);
                    alias = opaque;
                    return second;
                }
                internal static async Task ViaAlias(ValueTask<bool> opaque, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    await Alias(opaque);
                }
                internal static async Task ViaRebound(ValueTask<bool> opaque, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    await Rebound(opaque);
                }
                internal static async Task ViaReadonlyAlias(ValueTask<bool> opaque, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    await ReadonlyAlias(opaque);
                }
                internal static async Task ViaCopy(ValueTask<bool> opaque, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    await Copy(opaque);
                }
                internal static async Task ViaReadonlyView(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 6);
                    await ReadonlyView();
                }
                internal static async Task ViaConditional(bool chooseFirst, ValueTask<bool> opaque, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 7);
                    await Conditional(chooseFirst, opaque);
                }
            }
            """;

    /// <summary>参照の別名の代入と再束縛と readonly な別名の読取りを通常の値の複写から区別する判定</summary>
    /// <returns>出所不明の値が残る storage を待機する入口だけの診断の確認完了</returns>
    [Test]
    public async Task Effsys014_does_not_prove_a_value_from_stale_ref_storage()
    {
        var diagnostics = await RunConsumer(ReferenceSource);
        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 2)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 3)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 4)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 7)"
        );
    }
}
