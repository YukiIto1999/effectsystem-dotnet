using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>await foreach と await using が選ぶ interface の解放実装による境界の判定</summary>
public sealed class Effsys014AsyncDisposalTests
{
    /// <summary>DisposeAsync の Run 到達が異なる列挙子と資源を使う Composition 入口群</summary>
    private const string AsynchronousDisposalSource =
        TriggerFixture.Prelude
        + """


            internal struct ExplicitAsyncSequence : IAsyncDisposable
            {
                public ExplicitAsyncSequence GetAsyncEnumerator() => this;

                public ValueTask<bool> MoveNextAsync() => default;

                public int Current => 0;

                ValueTask IAsyncDisposable.DisposeAsync()
                {
                    Trigger.Fire();
                    return default;
                }
            }

            internal sealed class ExplicitAsyncResource : IAsyncDisposable
            {
                ValueTask IAsyncDisposable.DisposeAsync()
                {
                    Trigger.Fire();
                    return default;
                }
            }

            internal struct SafeAsyncSequence : IAsyncDisposable
            {
                public SafeAsyncSequence GetAsyncEnumerator() => this;

                public ValueTask<bool> MoveNextAsync() => default;

                public int Current => 0;

                ValueTask IAsyncDisposable.DisposeAsync() => default;
            }

            internal sealed class SafeAsyncResource : IAsyncDisposable
            {
                ValueTask IAsyncDisposable.DisposeAsync() => default;
            }

            internal static class Host
            {
                internal static async Task ViaExplicitAsyncSequence(ExplicitAsyncSequence sequence, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    await foreach (var item in sequence)
                        _ = item;
                }

                internal static async Task ViaExplicitAsyncResource(ExplicitAsyncResource resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    await using (resource)
                    {
                    }
                }

                internal static async Task ViaSafeAsyncSequence(SafeAsyncSequence sequence, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    await foreach (var item in sequence)
                        _ = item;
                }

                internal static async Task ViaSafeAsyncResource(SafeAsyncResource resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    await using (resource)
                    {
                    }
                }
            }
            """;

    /// <summary>選ばれた DisposeAsync の Run 到達による境界の除外</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_resolves_asynchronous_disposal_through_the_selected_interface_implementation()
    {
        var diagnostics = await RunConsumer(AsynchronousDisposalSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 2)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 3)"
        );
    }
}
