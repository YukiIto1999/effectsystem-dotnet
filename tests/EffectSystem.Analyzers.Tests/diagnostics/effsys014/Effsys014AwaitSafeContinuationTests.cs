using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>選ばれない継続登録の Run に依存しない境界の維持</summary>
public sealed class Effsys014AwaitSafeContinuationTests
{
    /// <summary>選ばれる継続登録が Run に到達しない awaiter を待つ Composition 入口群</summary>
    private const string SafeContinuationSource =
        TriggerFixture.Prelude
        + """


            internal sealed class SafeNotify : INotifyCompletion
            {
                private Action? _continuation;

                public SafeNotify GetAwaiter() => this;

                public bool IsCompleted => false;

                public void GetResult()
                {
                }

                public void OnCompleted(Action continuation) => _continuation = continuation;
            }

            internal sealed class ExplicitSafe : INotifyCompletion
            {
                private Action? _continuation;

                public ExplicitSafe GetAwaiter() => this;

                public bool IsCompleted => false;

                public void GetResult()
                {
                }

                void INotifyCompletion.OnCompleted(Action continuation) => _continuation = continuation;
            }

            internal sealed class CriticalSelected : ICriticalNotifyCompletion
            {
                private Action? _continuation;

                public CriticalSelected GetAwaiter() => this;

                public bool IsCompleted => false;

                public void GetResult()
                {
                }

                public void OnCompleted(Action continuation)
                {
                    Trigger.Fire();
                    _continuation = continuation;
                }

                public void UnsafeOnCompleted(Action continuation) => _continuation = continuation;
            }

            internal struct ExplicitCriticalSelected : ICriticalNotifyCompletion
            {
                private Action? _continuation;

                public ExplicitCriticalSelected GetAwaiter() => this;

                public bool IsCompleted => false;

                public void GetResult()
                {
                }

                void INotifyCompletion.OnCompleted(Action continuation)
                {
                    Trigger.Fire();
                    _continuation = continuation;
                }

                void ICriticalNotifyCompletion.UnsafeOnCompleted(Action continuation) => _continuation = continuation;
            }

            internal static class Host
            {
                internal static async Task ViaSafeNotify(SafeNotify awaitable, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    await awaitable;
                }

                internal static async Task ViaExplicitSafe(ExplicitSafe awaitable, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    await awaitable;
                }

                internal static async Task ViaCriticalSelected(CriticalSelected awaitable, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    await awaitable;
                }

                internal static async Task ViaExplicitCriticalSelected(ExplicitCriticalSelected awaitable, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    await awaitable;
                }
            }
            """;

    /// <summary>compiler が選ぶ継続登録だけに基づく Run への非到達の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_keeps_the_boundary_exception_when_the_selected_continuation_is_safe()
    {
        var diagnostics = await RunConsumer(SafeContinuationSource);

        await AssertSites(diagnostics, "EFFSYS014");
    }
}
