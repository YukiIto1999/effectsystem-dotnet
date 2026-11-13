using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>compiler が選ぶ継続登録の Run 到達による境界の除外</summary>
public sealed class Effsys014AwaitContinuationTests
{
    /// <summary>継続登録の呼出し先だけが Run に到達する awaiter を待つ Composition 入口群</summary>
    private const string RunningContinuationSource =
        TriggerFixture.Prelude
        + """


            internal sealed class UnsafeRuns : ICriticalNotifyCompletion
            {
                private Action? _continuation;

                public UnsafeRuns GetAwaiter() => this;

                public bool IsCompleted => false;

                public void GetResult()
                {
                }

                public void OnCompleted(Action continuation) => _continuation = continuation;

                public void UnsafeOnCompleted(Action continuation)
                {
                    Trigger.Fire();
                    _continuation = continuation;
                }
            }

            internal sealed class ExplicitNotifyRuns : INotifyCompletion
            {
                private Action? _continuation;

                public ExplicitNotifyRuns GetAwaiter() => this;

                public bool IsCompleted => false;

                public void GetResult()
                {
                }

                public void OnCompleted(Action continuation) => _continuation = continuation;

                void INotifyCompletion.OnCompleted(Action continuation)
                {
                    Trigger.Fire();
                    _continuation = continuation;
                }
            }

            internal struct ExplicitUnsafeRuns : ICriticalNotifyCompletion
            {
                private Action? _continuation;

                public ExplicitUnsafeRuns GetAwaiter() => this;

                public bool IsCompleted => false;

                public void GetResult()
                {
                }

                public void OnCompleted(Action continuation) => _continuation = continuation;

                public void UnsafeOnCompleted(Action continuation) => _continuation = continuation;

                void ICriticalNotifyCompletion.UnsafeOnCompleted(Action continuation)
                {
                    Trigger.Fire();
                    _continuation = continuation;
                }
            }

            internal class VirtualUnsafe : ICriticalNotifyCompletion
            {
                private Action? _continuation;

                public VirtualUnsafe GetAwaiter() => this;

                public bool IsCompleted => false;

                public void GetResult()
                {
                }

                public void OnCompleted(Action continuation) => _continuation = continuation;

                public virtual void UnsafeOnCompleted(Action continuation) => _continuation = continuation;
            }

            internal sealed class HookedUnsafe : VirtualUnsafe
            {
                public override void UnsafeOnCompleted(Action continuation) => Trigger.Fire();
            }

            internal static class Host
            {
                internal static async Task ViaUnsafeRuns(UnsafeRuns awaitable, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    await awaitable;
                }

                internal static async Task ViaExplicitNotifyRuns(ExplicitNotifyRuns awaitable, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    await awaitable;
                }

                internal static async Task ViaExplicitUnsafeRuns(ExplicitUnsafeRuns awaitable, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    await awaitable;
                }

                internal static async Task ViaVirtualUnsafe(VirtualUnsafe awaitable, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    await awaitable;
                }
            }
            """;

    /// <summary>interface の実装と派生先を含む継続登録の Run 到達の検出</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_withholds_the_boundary_exception_when_the_selected_continuation_reaches_run()
    {
        var diagnostics = await RunConsumer(RunningContinuationSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 2)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 3)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 4)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 5)"
        );
    }
}
