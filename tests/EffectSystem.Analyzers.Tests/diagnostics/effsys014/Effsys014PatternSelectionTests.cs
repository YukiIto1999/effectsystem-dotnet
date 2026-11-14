using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>compiler が解放 pattern の候補から選ぶ method の accessibility と overload による決定</summary>
public sealed class Effsys014PatternSelectionTests
{
    /// <summary>呼び出せない pattern と引数を補う overload を持つ資源を await using で解放する Composition 入口群</summary>
    private const string AsynchronousSelectionSource =
        TriggerFixture.Prelude
        + """


            internal sealed class HiddenRunningPattern : IAsyncDisposable
            {
                private ValueTask DisposeAsync()
                {
                    Trigger.Fire();
                    return default;
                }

                ValueTask IAsyncDisposable.DisposeAsync() => default;
            }

            internal sealed class HiddenSafePattern : IAsyncDisposable
            {
                private ValueTask DisposeAsync() => default;

                ValueTask IAsyncDisposable.DisposeAsync()
                {
                    Trigger.Fire();
                    return default;
                }
            }

            internal sealed class OverloadedPattern : IAsyncDisposable
            {
                public ValueTask DisposeAsync() => default;

                public ValueTask DisposeAsync(CancellationToken cancellationToken = default)
                {
                    Trigger.Fire();
                    return default;
                }

                ValueTask IAsyncDisposable.DisposeAsync() => default;
            }

            internal static class Host
            {
                internal static async Task ViaHiddenRunningPattern(HiddenRunningPattern resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    await using (resource)
                    {
                    }
                }

                internal static async Task ViaHiddenSafePattern(HiddenSafePattern resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    await using (resource)
                    {
                    }
                }

                internal static async Task ViaOverloadedPattern(OverloadedPattern resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    await using (resource)
                    {
                    }
                }
            }
            """;

    /// <summary>引数を補う overload を持つ ref struct の資源を using で解放する Composition 入口群</summary>
    private const string ReferenceLikeSelectionSource =
        TriggerFixture.Prelude
        + """


            internal ref struct OverloadedRef
            {
                public void Dispose()
                {
                }

                public void Dispose(bool disposing = true) => Trigger.Fire();
            }

            internal ref struct RunningRef
            {
                public void Dispose() => Trigger.Fire();
            }

            internal static class Host
            {
                internal static void ViaOverloadedRef(OverloadedRef resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    using (resource)
                    {
                    }
                }

                internal static void ViaDeclaredOverloadedRef(OverloadedRef resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    using var alias = resource;
                }

                internal static void ViaRunningRef(RunningRef resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    using (resource)
                    {
                    }
                }
            }
            """;

    /// <summary>参照できない DisposeAsync と引数を補う DisposeAsync を選ばない await using の判定</summary>
    /// <returns>interface の実装が Run へ届く入口だけの診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_selects_the_accessible_parameterless_async_pattern_or_the_interface()
    {
        var diagnostics = await RunConsumer(AsynchronousSelectionSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 3)"
        );
    }

    /// <summary>引数を補う Dispose を選ばない ref struct の using の判定</summary>
    /// <returns>引数なしの Dispose が Run へ届く入口だけの診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_selects_the_parameterless_pattern_for_reference_like_resources()
    {
        var diagnostics = await RunConsumer(ReferenceLikeSelectionSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 4)"
        );
    }
}
