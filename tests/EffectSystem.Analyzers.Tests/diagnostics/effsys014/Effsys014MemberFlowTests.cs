using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>helper の引数が field か property へ書かれてから timeout へ届くまでの Deadline 由来の追跡</summary>
public sealed class Effsys014MemberFlowTests
{
    /// <summary>helper が引数を field と property へ保存する hop 群と期限と無関係な上限を保存する hop</summary>
    private const string MemberSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal sealed class Gateway
        {
            private TimeSpan _delay;
            private TimeSpan _independent;

            internal TimeSpan Limit { get; private set; }

            internal Task ViaField(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Store(deadline.Remaining(clock));
                return Task.Delay(_delay, token);
            }

            internal Task ViaProperty(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Configure(deadline.Remaining(clock));
                return Task.Delay(Limit, token);
            }

            internal Task Independent(TimeSpan own, CancellationToken token)
            {
                Keep(own);
                return Task.Delay(_independent, token);
            }

            private void Store(TimeSpan duration) => _delay = duration;

            private void Configure(TimeSpan duration) => Limit = duration;

            private void Keep(TimeSpan duration) => _independent = duration;
        }
        """;

    /// <summary>helper の引数と field・property への書込みと後続の timeout を一つの流れとして結ぶ判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_a_helper_argument_through_a_member_write_into_a_timeout()
    {
        var diagnostics = await RunConsumer(MemberSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(_delay, token)",
            "Task.Delay(Limit, token)"
        );
    }
}
