using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>helper の合体代入が field か property へ書く遅延の由来</summary>
public sealed class Effsys014CoalescingMemberTests
{
    /// <summary>helper が合体代入で Deadline 由来の遅延を field と property へ書く hop 群と、期限と無関係な値だけを別の member へ書く hop</summary>
    private const string MemberSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal sealed class Gateway
        {
            private TimeSpan? _delay;
            private TimeSpan? _independent;

            internal TimeSpan? Limit { get; private set; }

            internal async Task ViaField(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Fill(deadline, clock);
                await Task.Delay(_delay ?? TimeSpan.Zero, token);
            }

            internal async Task ViaProperty(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Configure(deadline, clock);
                await Task.Delay(Limit ?? TimeSpan.Zero, token);
            }

            internal async Task Independent(Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                Keep(own);
                await Task.Delay(_independent ?? TimeSpan.Zero, token);
            }

            private void Fill(Deadline deadline, TimeProvider clock) =>
                _delay ??= deadline.Remaining(clock);

            private void Configure(Deadline deadline, TimeProvider clock)
            {
                Limit ??= deadline.Remaining(clock);
            }

            private void Keep(TimeSpan duration) => _independent ??= duration;
        }
        """;

    /// <summary>helper の合体代入が書く member を後続の timeout が読む流れと、無関係な member への書込みが由来を持たない判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_a_coalescing_assignment_through_a_member_write_into_a_timeout()
    {
        var diagnostics = await RunConsumer(MemberSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(_delay ?? TimeSpan.Zero, token)",
            "Task.Delay(Limit ?? TimeSpan.Zero, token)"
        );
    }
}
