using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>helper が実引数を渡して呼ぶ delegate の結果が member への書込みと再帰と未知の delegate を経る場合の Deadline 由来の遅延の追跡</summary>
public sealed class Effsys014DelegateCallbackFlowTests
{
    /// <summary>callback の実引数の使用に応じて member の値の由来が異なる hop 群</summary>
    private const string MemberSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal sealed class Ignoring
        {
            private TimeSpan _delay;

            internal Task Run(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Store(_ => TimeSpan.FromSeconds(1), deadline.Remaining(clock));
                return Task.Delay(_delay, token);
            }

            private void Store(Func<TimeSpan, TimeSpan> shape, TimeSpan raw) => _delay = shape(raw);
        }

        internal sealed class Passing
        {
            private TimeSpan _delay;

            internal Task Run(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Store(span => span, deadline.Remaining(clock));
                return Task.Delay(_delay, token);
            }

            private void Store(Func<TimeSpan, TimeSpan> shape, TimeSpan raw) => _delay = shape(raw);
        }
        """;

    /// <summary>入力を捨てる callback と転送する callback を再帰する helper 経由で呼ぶ hop 群</summary>
    private const string RecursiveSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task RecursiveIgnored(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Retry(_ => TimeSpan.FromSeconds(1), deadline.Remaining(clock), 3, token);

            internal static Task RecursivePassed(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Retry(span => span, deadline.Remaining(clock), 3, token);

            private static Task Retry(Func<TimeSpan, TimeSpan> shape, TimeSpan raw, int attempts, CancellationToken token) =>
                attempts == 0
                    ? Task.Delay(shape(raw), token)
                    : Retry(shape, shape(raw), attempts - 1, token);
        }
        """;

    /// <summary>呼出し先を解決できない callback に受け取った遅延を渡す hop 群</summary>
    private const string UnknownSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task ViaHelper(
                Deadline deadline, TimeProvider clock, Func<TimeSpan, TimeSpan> shape, CancellationToken token) =>
                Wait(shape, deadline.Remaining(clock), token);

            internal static Task Direct(
                Deadline deadline, TimeProvider clock, Func<TimeSpan, TimeSpan> shape, CancellationToken token) =>
                Task.Delay(shape(deadline.Remaining(clock)), token);

            private static Task Wait(Func<TimeSpan, TimeSpan> shape, TimeSpan raw, CancellationToken token) =>
                Task.Delay(shape(raw), token);
        }
        """;

    /// <summary>callback が使用する実引数だけから member へ伝わる由来の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_binds_the_actual_arguments_of_a_callback_whose_result_a_helper_stores()
    {
        var diagnostics = await RunConsumer(MemberSource);

        await AssertSites(diagnostics, "EFFSYS014", "Task.Delay(_delay, token)");
    }

    /// <summary>callback の結果を実引数にする再帰を経た遅延の由来の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_binds_callback_arguments_across_a_recursive_helper()
    {
        var diagnostics = await RunConsumer(RecursiveSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Retry(span => span, deadline.Remaining(clock), 3, token)"
        );
    }

    /// <summary>追跡できない delegate は渡された遅延を結果へ運び得るものとして扱い続ける判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_treats_an_unknown_callback_as_carrying_its_arguments()
    {
        var diagnostics = await RunConsumer(UnknownSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Wait(shape, deadline.Remaining(clock), token)",
            "Task.Delay(shape(deadline.Remaining(clock)), token)"
        );
    }
}
