using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>delegate を保持する代入先への合体代入の式そのものが持つ delegate の呼出し先</summary>
public sealed class Effsys014CoalescingDelegateValueTests
{
    /// <summary>合体代入の式を直接呼ぶ hop 群と、helper の delegate 引数として渡す hop 群と、factory の戻り値にする hop 群と、期限と無関係な対照群</summary>
    private const string ValueSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal sealed class Gateway
        {
            private Func<TimeProvider, TimeSpan>? _remaining;
            private Func<TimeProvider, TimeSpan>? _limit;

            internal static Task Assigned(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = null;
                return Task.Delay((source ??= () => deadline.Remaining(clock))(), token);
            }

            internal static Task Retained(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = () => deadline.Remaining(clock);
                return Task.Delay((source ??= () => TimeSpan.FromSeconds(5))(), token);
            }

            internal static Task IndependentDirect(Deadline deadline, TimeProvider clock, TimeSpan own, CancellationToken token)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                return Task.Delay((source ??= () => own)(), token);
            }

            internal void Capture(Deadline deadline) => _remaining = deadline.Remaining;

            internal Task Existing(TimeProvider clock, CancellationToken token) =>
                Task.Delay((_remaining ??= Limit)(clock), token);

            internal Task IndependentExisting(TimeProvider clock, CancellationToken token) =>
                Task.Delay((_limit ??= Limit)(clock), token);

            internal static Task Passed(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = null;
                return Task.Delay(Invoke(source ??= () => deadline.Remaining(clock)), token);
            }

            internal static Task IndependentPassed(TimeSpan own, CancellationToken token)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                return Task.Delay(Invoke(source ??= () => own), token);
            }

            internal static Task Returned(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Choose(deadline, clock)(), token);

            internal static Task IndependentReturned(TimeSpan own, CancellationToken token) =>
                Task.Delay(ChooseOwn(own)(), token);

            private static TimeSpan Invoke(Func<TimeSpan> source) => source();

            private static Func<TimeSpan> Choose(Deadline deadline, TimeProvider clock)
            {
                Func<TimeSpan>? source = null;
                return source ??= () => deadline.Remaining(clock);
            }

            private static Func<TimeSpan> ChooseOwn(TimeSpan own)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                return source ??= () => own;
            }

            private static TimeSpan Limit(TimeProvider clock) => TimeSpan.FromSeconds(5);
        }
        """;

    /// <summary>代入先が null なら右辺の delegate が、null でなければ代入先に既にある delegate が評価されて式の呼出しから timeout へ届く診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_the_evaluated_alternative_of_a_coalescing_assignment_delegate()
    {
        var diagnostics = await RunConsumer(ValueSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS014",
            ("Assigned", "Task.Delay((source ??= () => deadline.Remaining(clock))(), token)"),
            ("Retained", "Task.Delay((source ??= () => TimeSpan.FromSeconds(5))(), token)"),
            ("Existing", "Task.Delay((_remaining ??= Limit)(clock), token)"),
            ("Passed", "Task.Delay(Invoke(source ??= () => deadline.Remaining(clock)), token)"),
            ("Returned", "Task.Delay(Choose(deadline, clock)(), token)")
        );
    }
}
