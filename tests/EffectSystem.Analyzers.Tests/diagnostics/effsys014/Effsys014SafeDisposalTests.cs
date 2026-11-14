using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>選ばれない解放の Run に依存しない境界の維持</summary>
public sealed class Effsys014SafeDisposalTests
{
    /// <summary>解放が存在しないか選ばれた解放が Run に到達しない Composition 入口群</summary>
    private const string SafeDisposalSource =
        TriggerFixture.Prelude
        + """


            internal sealed class SealedSequence
            {
                public SealedSequence GetEnumerator() => this;

                public bool MoveNext() => false;

                public int Current => 0;
            }

            internal struct StructSequence
            {
                public StructSequence GetEnumerator() => this;

                public bool MoveNext() => false;

                public int Current => 0;
            }

            internal struct UnusedPublicDisposeSequence : IDisposable
            {
                public UnusedPublicDisposeSequence GetEnumerator() => this;

                public bool MoveNext() => false;

                public int Current => 0;

                public void Dispose() => Trigger.Fire();

                void IDisposable.Dispose()
                {
                }
            }

            internal sealed class ExplicitDisposableSequence : IDisposable
            {
                public ExplicitDisposableSequence GetEnumerator() => this;

                public bool MoveNext() => false;

                public int Current => 0;

                void IDisposable.Dispose()
                {
                }
            }

            internal sealed class UnusedPublicDisposeResource : IDisposable
            {
                public void Dispose() => Trigger.Fire();

                void IDisposable.Dispose()
                {
                }
            }

            internal static class Host
            {
                internal static void ViaSealedSequence(SealedSequence sequence, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    foreach (var item in sequence)
                        _ = item;
                }

                internal static void ViaStructSequence(StructSequence sequence, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    foreach (var item in sequence)
                        _ = item;
                }

                internal static void ViaUnusedPublicDisposeSequence(UnusedPublicDisposeSequence sequence, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    foreach (var item in sequence)
                        _ = item;
                }

                internal static void ViaExplicitDisposableSequence(ExplicitDisposableSequence sequence, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    foreach (var item in sequence)
                        _ = item;
                }

                internal static void ViaUnusedPublicDisposeResource(UnusedPublicDisposeResource resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 6);
                    using (resource)
                    {
                    }
                }
            }
            """;

    /// <summary>compiler が選ぶ解放だけに基づく Run への非到達の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_keeps_the_boundary_exception_when_the_selected_disposal_is_safe()
    {
        var diagnostics = await RunConsumer(SafeDisposalSource);

        await AssertSites(diagnostics, "EFFSYS014");
    }
}
