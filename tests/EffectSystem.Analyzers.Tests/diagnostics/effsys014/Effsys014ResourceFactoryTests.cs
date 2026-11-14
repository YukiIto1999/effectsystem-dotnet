using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>factory の戻り値の実行時型に基づく解放による Run 到達の判定</summary>
public sealed class Effsys014ResourceFactoryTests
{
    /// <summary>利用側と framework の factory が返す CancellationTokenSource を解放する Composition 入口群</summary>
    private const string FactorySource =
        TriggerFixture.Prelude
        + """


            internal sealed class RunningSource : CancellationTokenSource
            {
                public RunningSource()
                {
                }

                protected override void Dispose(bool disposing)
                {
                    Trigger.Fire();
                    base.Dispose(disposing);
                }
            }

            internal static class Host
            {
                internal static void ViaSourceFactory(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var own = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    using var made = Make();
                }

                internal static void ViaFrameworkFactory(CancellationToken token, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var own = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    using var linked = CancellationTokenSource.CreateLinkedTokenSource(token);
                }

                private static CancellationTokenSource Make() => new RunningSource();
            }
            """;

    /// <summary>framework の factory の戻り値契約に限定した解放の非到達の証明</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_proves_only_the_framework_linked_token_source_factory_as_a_resource()
    {
        var diagnostics = await RunConsumer(FactorySource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 2)"
        );
    }
}
