using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>ValueTask 系の待機が利用側の IValueTaskSource を起動し得る値の起源による Run 到達の判定</summary>
public sealed partial class Effsys014ValueTaskOriginTests
{
    /// <summary>待機する ValueTask の起源を証明できない Composition 入口群</summary>
    private const string OpaqueOriginSource =
        TriggerFixture.Prelude
        + """


            internal static class Producers
            {
                internal static ValueTask<bool> Forward(ValueTask<bool> value) => value;
            }

            internal sealed class StoredEnumerator
            {
                private readonly ValueTask<bool> _pending;

                public StoredEnumerator(ValueTask<bool> pending)
                {
                    _pending = pending;
                }

                public StoredEnumerator GetAsyncEnumerator() => this;

                public ValueTask<bool> MoveNextAsync() => _pending;

                public int Current => 0;
            }

            internal sealed class StoredDisposal : IAsyncDisposable
            {
                private readonly ValueTask _pending;

                public StoredDisposal(ValueTask pending)
                {
                    _pending = pending;
                }

                public ValueTask DisposeAsync() => _pending;
            }

            internal sealed class ExplicitStoredDisposal : IAsyncDisposable
            {
                private readonly ValueTask _pending;

                public ExplicitStoredDisposal(ValueTask pending)
                {
                    _pending = pending;
                }

                ValueTask IAsyncDisposable.DisposeAsync() => _pending;
            }

            internal static class Host
            {
                internal static ValueTask<bool> Stored;

                internal static async Task ViaParameter(ValueTask<bool> pending, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    await pending;
                }

                internal static async Task ViaForwardedParameter(ValueTask<bool> pending, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    await Producers.Forward(pending);
                }

                internal static async Task ViaField(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    await Stored;
                }

                internal static async Task ViaConfiguredParameter(ConfiguredValueTaskAwaitable<bool> pending, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    await pending;
                }

                internal static async Task ViaLocalAlias(ValueTask<bool> pending, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 6);
                    var alias = pending;
                    await alias;
                }

                internal static async Task ViaMixedBranch(bool flag, ValueTask<bool> pending, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 7);
                    await (flag ? default : pending);
                }

                internal static async Task ViaCycleWithOpaqueWrite(int count, bool choosePrevious, ValueTask<bool> pending, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 8);
                    var current = default(ValueTask<bool>);
                    for (var iteration = 0; iteration < count; iteration++)
                    {
                        var next = current;
                        current = choosePrevious ? next : pending;
                    }

                    await current;
                }

                internal static async Task ViaStoredMoveNext(StoredEnumerator resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 9);
                    await foreach (var item in resource)
                        _ = item;
                }

                internal static async Task ViaStoredPatternDisposal(StoredDisposal resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 10);
                    await using (resource)
                    {
                    }
                }

                internal static async Task ViaStoredExplicitDisposal(ValueTask pending, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 11);
                    await using IAsyncDisposable resource = new ExplicitStoredDisposal(pending);
                }
            }
            """;

    /// <summary>引数・field・転送した引数・Configured の引数・alias・循環の中の不明な書込み・暗黙の MoveNextAsync と DisposeAsync の戻り値による待機の起源の不証明</summary>
    /// <returns>全ての入口に境界の例外を与えない診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_withholds_the_boundary_exception_for_value_tasks_of_unproven_origin()
    {
        var diagnostics = await RunConsumer(OpaqueOriginSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 2)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 3)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 4)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 5)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 6)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 7)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 8)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 9)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 10)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 11)"
        );
    }
}
