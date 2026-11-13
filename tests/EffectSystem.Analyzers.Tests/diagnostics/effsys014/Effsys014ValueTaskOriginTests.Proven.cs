using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>framework だけから作られる ValueTask の待機に対する境界の例外の判定</summary>
public sealed partial class Effsys014ValueTaskOriginTests
{
    /// <summary>待機する ValueTask の起源が framework だけで作られると証明できる Composition 入口群</summary>
    private const string ProvenOriginSource =
        TriggerFixture.Prelude
        + """


            internal static class Producers
            {
                internal static ValueTask<bool> Default() => default;

                internal static async ValueTask<bool> Completed()
                {
                    await Task.CompletedTask;
                    return true;
                }

                internal static async ValueTask Finished() => await Task.CompletedTask;

                internal static ValueTask<bool> Chained() => Completed();
            }

            internal sealed class ProvenEnumerator
            {
                public ProvenEnumerator GetAsyncEnumerator() => this;

                public ValueTask<bool> MoveNextAsync() => Producers.Completed();

                public int Current => 0;
            }

            internal sealed class ProvenDisposal : IAsyncDisposable
            {
                public ValueTask DisposeAsync() => Producers.Finished();
            }

            internal static class Host
            {
                internal static async Task ViaDefaultProducer(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    await Producers.Default();
                }

                internal static async Task ViaFrameworkBuiltProducer(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    await Producers.Completed();
                }

                internal static async Task ViaLocalAlias(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    var pending = Producers.Completed();
                    await pending;
                }

                internal static async Task ViaBranchUnion(bool flag, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    await (flag ? Producers.Completed() : Producers.Default());
                }

                internal static async Task ViaOverwrittenParameter(ValueTask<bool> pending, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 6);
                    pending = default;
                    await pending;
                }

                internal static async Task ViaCycle(int count, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 7);
                    var current = default(ValueTask<bool>);
                    for (var iteration = 0; iteration < count; iteration++)
                    {
                        var next = current;
                        current = next;
                    }

                    await current;
                }

                internal static async Task ViaChainedProducer(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 8);
                    await Producers.Chained();
                }

                internal static async Task ViaProvenMoveNext(ProvenEnumerator resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 9);
                    await foreach (var item in resource)
                        _ = item;
                }

                internal static async Task ViaProvenPatternDisposal(ProvenDisposal resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 10);
                    await using (resource)
                    {
                    }
                }
            }
            """;

    /// <summary>default と framework の async method と全ての戻り値を証明できる source の生成元と変数の合流と循環の待機の判定</summary>
    /// <returns>全ての入口で境界の例外を維持する診断が無いことの確認完了</returns>
    [Test]
    public async Task Effsys014_keeps_the_boundary_exception_for_value_tasks_of_proven_origin()
    {
        var diagnostics = await RunConsumer(ProvenOriginSource);

        await AssertSites(diagnostics, "EFFSYS014");
    }
}
