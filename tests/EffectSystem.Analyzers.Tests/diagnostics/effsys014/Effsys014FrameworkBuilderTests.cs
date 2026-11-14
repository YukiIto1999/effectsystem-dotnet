using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>framework の async method builder を使う入口の境界の維持</summary>
public sealed class Effsys014FrameworkBuilderTests
{
    /// <summary>戻り値の型と method の属性で選ばれる標準 builder を使う Composition 入口群</summary>
    private const string FrameworkBuilderSource =
        TriggerFixture.Prelude
        + """


            internal static class Host
            {
                internal static async Task ViaTask(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    await Task.CompletedTask;
                }

                internal static async Task<int> ViaTaskOfInt(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    await Task.CompletedTask;
                    return 1;
                }

                internal static async ValueTask ViaValueTask(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    await Task.CompletedTask;
                }

                internal static async ValueTask<int> ViaValueTaskOfInt(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    await Task.CompletedTask;
                    return 1;
                }

                internal static async void ViaVoid(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 6);
                    await Task.CompletedTask;
                }

                [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
                internal static async ValueTask ViaPooling(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 7);
                    await Task.CompletedTask;
                }

                internal static async Task ViaLocalFunction(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 8);
                    await Local();

                    static async Task Local() => await Task.CompletedTask;
                }
            }
            """;

    /// <summary>標準 builder の種類に依存しない境界の維持</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_keeps_the_boundary_exception_for_framework_async_method_builders()
    {
        var diagnostics = await RunConsumer(FrameworkBuilderSource);

        await AssertSites(diagnostics, "EFFSYS014");
    }
}
