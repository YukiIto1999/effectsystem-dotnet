using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>foreach と using が選ぶ解放実装による Run 到達の判定</summary>
public sealed class Effsys014EnumeratorDisposalTests
{
    /// <summary>解放だけが Run に到達する列挙子と資源を使う Composition 入口群</summary>
    private const string RunningDisposalSource =
        TriggerFixture.Prelude
        + """


            internal struct ExplicitStructSequence : IDisposable
            {
                public ExplicitStructSequence GetEnumerator() => this;

                public bool MoveNext() => false;

                public int Current => 0;

                void IDisposable.Dispose() => Trigger.Fire();
            }

            internal struct DecoyStructSequence : IDisposable
            {
                public DecoyStructSequence GetEnumerator() => this;

                public bool MoveNext() => false;

                public int Current => 0;

                public void Dispose()
                {
                }

                void IDisposable.Dispose() => Trigger.Fire();
            }

            internal class OpenSequence
            {
                public OpenSequence GetEnumerator() => this;

                public bool MoveNext() => false;

                public int Current => 0;
            }

            internal sealed class DisposingSequence : OpenSequence, IDisposable
            {
                public void Dispose() => Trigger.Fire();
            }

            internal sealed class DecoyResource : IDisposable
            {
                public void Dispose()
                {
                }

                void IDisposable.Dispose() => Trigger.Fire();
            }

            internal static class Host
            {
                internal static void ViaExplicitStructSequence(ExplicitStructSequence sequence, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    foreach (var item in sequence)
                        _ = item;
                }

                internal static void ViaDecoyStructSequence(DecoyStructSequence sequence, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    foreach (var item in sequence)
                        _ = item;
                }

                internal static void ViaRuntimeDisposable(OpenSequence sequence, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    foreach (var item in sequence)
                        _ = item;
                }

                internal static void ViaDecoyResource(DecoyResource resource, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    using (resource)
                    {
                    }
                }
            }
            """;

    /// <summary>interface の実装と派生先を含む解放の Run 到達による境界の除外</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_withholds_the_boundary_exception_when_the_selected_disposal_reaches_run()
    {
        var diagnostics = await RunConsumer(RunningDisposalSource);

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
