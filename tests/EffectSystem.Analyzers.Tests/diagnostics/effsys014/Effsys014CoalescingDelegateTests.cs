using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>合体代入が delegate を保持する member へ書く delegate の追跡</summary>
public sealed class Effsys014CoalescingDelegateTests
{
    /// <summary>Remaining の method group を合体代入で保存して呼ぶ hop 群と、helper の delegate 引数を合体代入で保存して呼ぶ hop 群と、helper の引数を捕捉する lambda を合体代入で保存して呼ぶ hop 群と、期限と無関係な delegate を同じ形で保存して呼ぶ対照群</summary>
    private const string DelegateSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal sealed class Gateway
        {
            private Func<TimeProvider, TimeSpan>? _remaining;
            private Func<TimeProvider, TimeSpan>? _stored;
            private Func<TimeProvider, TimeSpan>? _limit;
            private Func<TimeProvider, TimeSpan>? _kept;
            private Func<TimeSpan>? _callback;
            private Func<TimeSpan>? _steady;

            internal void Capture(Deadline deadline) => _remaining ??= deadline.Remaining;

            internal Task Direct(TimeProvider clock, CancellationToken token) =>
                Task.Delay(_remaining!(clock), token);

            internal Task ViaHelper(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Remember(deadline.Remaining);
                return Task.Delay(_stored!(clock), token);
            }

            internal Task ViaCapture(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Assign(deadline, clock);
                var delay = _callback!();
                return Task.Delay(delay, token);
            }

            internal void Hold() => _limit ??= Limit;

            internal Task IndependentDirect(TimeProvider clock, CancellationToken token) =>
                Task.Delay(_limit!(clock), token);

            internal Task IndependentHelper(TimeProvider clock, CancellationToken token)
            {
                Keep(Limit);
                return Task.Delay(_kept!(clock), token);
            }

            internal Task IndependentCapture(CancellationToken token)
            {
                Settle();
                var delay = _steady!();
                return Task.Delay(delay, token);
            }

            private void Remember(Func<TimeProvider, TimeSpan> remaining) => _stored ??= remaining;

            private void Keep(Func<TimeProvider, TimeSpan> limit) => _kept ??= limit;

            private void Assign(Deadline deadline, TimeProvider clock) =>
                _callback ??= () => deadline.Remaining(clock);

            private void Settle() => _steady ??= () => TimeSpan.FromSeconds(5);

            private static TimeSpan Limit(TimeProvider clock) => TimeSpan.FromSeconds(5);
        }
        """;

    /// <summary>合体代入が書いた delegate 自体と、helper が合体代入で保存した呼出し元の delegate 実引数と、helper の引数を捕捉する lambda の呼出しが timeout へ届く判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_a_delegate_stored_by_a_coalescing_assignment()
    {
        var diagnostics = await RunConsumer(DelegateSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(_remaining!(clock), token)",
            "Task.Delay(_stored!(clock), token)",
            "Task.Delay(delay, token)"
        );
    }
}
