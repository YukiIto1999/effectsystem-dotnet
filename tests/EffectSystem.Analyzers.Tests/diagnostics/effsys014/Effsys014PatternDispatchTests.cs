using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>選ばれた解放 method の呼出し先を資源の静的な型と実行時の型から確定する判定</summary>
public sealed class Effsys014PatternDispatchTests
{
    /// <summary>virtual の DisposeAsync と静的な型の interface が選ぶ実装が異なる資源を使う Composition 入口群</summary>
    private const string DispatchSource =
        TriggerFixture.Prelude
        + """


            internal class VirtualPattern : IAsyncDisposable
            {
                public VirtualPattern()
                {
                }

                public virtual ValueTask DisposeAsync() => default;

                ValueTask IAsyncDisposable.DisposeAsync() => default;
            }

            internal sealed class RunningOverride : VirtualPattern
            {
                public override ValueTask DisposeAsync()
                {
                    Trigger.Fire();
                    return default;
                }
            }

            internal sealed class SafeOverride : VirtualPattern
            {
                public SafeOverride()
                {
                }

                public override ValueTask DisposeAsync() => default;
            }

            internal sealed class PublicRunningResource : IAsyncDisposable
            {
                public PublicRunningResource()
                {
                }

                public ValueTask DisposeAsync()
                {
                    Trigger.Fire();
                    return default;
                }

                ValueTask IAsyncDisposable.DisposeAsync() => default;
            }

            internal sealed class ExplicitRunningResource : IAsyncDisposable
            {
                public ExplicitRunningResource()
                {
                }

                public ValueTask DisposeAsync() => default;

                ValueTask IAsyncDisposable.DisposeAsync()
                {
                    Trigger.Fire();
                    return default;
                }
            }

            internal static class Host
            {
                internal static async Task ViaOpenVirtual(VirtualPattern resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    await using (resource)
                    {
                    }
                }

                internal static async Task ViaSealedRunningOverride(RunningOverride resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    await using (resource)
                    {
                    }
                }

                internal static async Task ViaSealedSafeOverride(SafeOverride resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    await using (resource)
                    {
                    }
                }

                internal static async Task ViaExactSafeOverride(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    await using VirtualPattern resource = new SafeOverride();
                }

                internal static async Task ViaInterfaceOverPublicRunning(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 6);
                    await using IAsyncDisposable resource = new PublicRunningResource();
                }

                internal static async Task ViaInterfaceOverExplicitRunning(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 7);
                    await using IAsyncDisposable resource = new ExplicitRunningResource();
                }
            }
            """;

    /// <summary>型が確定しない virtual の呼出し先を Run へ届かないと扱わず確定した呼出し先だけを辿る判定</summary>
    /// <returns>確定しない呼出し先と確定した Run への到達だけの診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_resolves_the_selected_pattern_only_against_a_determined_receiver_type()
    {
        var diagnostics = await RunConsumer(DispatchSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 2)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 3)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 7)"
        );
    }
}
