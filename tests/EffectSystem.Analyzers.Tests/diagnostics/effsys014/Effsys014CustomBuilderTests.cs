using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>未知の async method builder の protocol による境界の除外</summary>
public sealed class Effsys014CustomBuilderTests
{
    /// <summary>利用側の async method builder を直接か helper 経由で起動する Composition 入口群</summary>
    private const string CustomBuilderSource =
        BuilderFixture.Source
        + """


            internal static class Host
            {
                internal static async RunningTask ViaTaskLikeType(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                }

                [AsyncMethodBuilder(typeof(RunningTaskBuilder))]
                internal static async Task ViaMethodOverride(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                }

                internal static async Task ViaAsyncHelper(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    _ = Helper();
                    await Task.CompletedTask;
                }

                internal static async Task ViaLocalFunction(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    _ = Local();
                    await Task.CompletedTask;

                    static async RunningTask Local()
                    {
                    }
                }

                internal static async Task ViaAsyncLambda(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 6);
                    Func<RunningTask> make = async () =>
                    {
                    };
                    _ = make();
                    await Task.CompletedTask;
                }

                private static async RunningTask Helper()
                {
                }
            }
            """;

    /// <summary>compiler が暗黙に呼ぶ利用側の builder を含む入口の除外</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_withholds_the_boundary_exception_when_the_async_method_builder_is_not_the_framework_builder()
    {
        var diagnostics = await RunConsumer(CustomBuilderSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 2)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 3)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 4)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 5)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 6)"
        );
    }
}
