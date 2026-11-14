using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>制御移譲と戻り辺で変わる期限の同一性の検査</summary>
public sealed class Effsys015ControlTransferTests
{
    /// <summary>break で元の期限への代入を飛ばす場合の置換の拒否</summary>
    /// <returns>分岐後に渡す期限の診断の確認完了</returns>
    [Test]
    public async Task Effsys015_rejects_a_replacement_that_survives_a_break()
    {
        var diagnostics = await RunConsumer(
            """
            using System;
            using EffectSystem.Domain;
            namespace Probe.Infrastructure;
            internal static class Host
            {
                internal static DateTimeOffset Next(Deadline deadline) => deadline.At;
                internal static DateTimeOffset Forward(Deadline deadline, bool skip, bool repeat)
                {
                    var value = new Deadline(deadline.At.AddMinutes(1));
                    do
                    {
                        if (skip) break;
                        value = deadline;
                    } while (repeat);
                    return Next(value);
                }
            }
            """
        );
        await AssertSites(diagnostics, "EFFSYS015", "value");
    }

    /// <summary>呼出しより後の置換が次の反復の呼出しへ届く経路の拒否</summary>
    /// <returns>反復内で渡す期限の診断の確認完了</returns>
    [Test]
    public async Task Effsys015_tracks_replacements_from_later_source_positions_through_backedges()
    {
        var diagnostics = await RunConsumer(
            """
            using System;
            using EffectSystem.Domain;
            namespace Probe.Infrastructure;
            internal static class Host
            {
                internal static DateTimeOffset Next(Deadline deadline) => deadline.At;
                internal static DateTimeOffset Forward(Deadline deadline, bool repeat)
                {
                    var value = deadline;
                    DateTimeOffset last;
                    do
                    {
                        last = Next(value);
                        value = new Deadline(deadline.At.AddMinutes(1));
                    } while (repeat);
                    return last;
                }
            }
            """
        );
        await AssertSites(diagnostics, "EFFSYS015", "value");
    }
}
