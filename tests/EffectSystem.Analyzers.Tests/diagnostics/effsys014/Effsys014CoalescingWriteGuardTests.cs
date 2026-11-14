using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>位置で追えない書込みを受ける delegate の代入先が合体代入の右辺を評価しないと証明されない境界</summary>
public sealed class Effsys014CoalescingWriteGuardTests
{
    /// <summary>独立した delegate を持つ代入先を参照渡しか out か捕捉か分解か参照の別名で null へ戻した後に、合体代入の式として呼ぶ形と合体代入の後に読んで呼ぶ形の入口群</summary>
    private const string GuardSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task OutWrite(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                Clear(out source);
                return Task.Delay((source ??= () => deadline.Remaining(clock))(), token);
            }

            internal static Task OutStored(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                Clear(out source);
                source ??= () => deadline.Remaining(clock);
                return Task.Delay(source(), token);
            }

            internal static Task RefWrite(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                Reset(ref source);
                return Task.Delay((source ??= () => deadline.Remaining(clock))(), token);
            }

            internal static Task LocalFunctionWrite(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                void Drop() => source = null;
                Drop();
                return Task.Delay((source ??= () => deadline.Remaining(clock))(), token);
            }

            internal static Task LambdaWrite(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                Action drop = () => source = null;
                drop();
                source ??= () => deadline.Remaining(clock);
                return Task.Delay(source(), token);
            }

            internal static Task Deconstructed(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                (source, _) = (null, 0);
                return Task.Delay((source ??= () => deadline.Remaining(clock))(), token);
            }

            internal static Task Aliased(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeSpan>? source = () => TimeSpan.FromSeconds(5);
                ref var alias = ref source;
                alias = null;
                return Task.Delay((source ??= () => deadline.Remaining(clock))(), token);
            }

            private static void Clear(out Func<TimeSpan>? source) => source = null;

            private static void Reset(ref Func<TimeSpan>? source) => source = null;
        }
        """;

    /// <summary>位置で追えない書込みが null へ戻し得る代入先の右辺は評価され得るので、期限に由来する遅延が timeout へ届く診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_keeps_the_coalescing_right_side_when_the_target_has_untracked_writes()
    {
        var diagnostics = await RunConsumer(GuardSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS014",
            ("OutWrite", "Task.Delay((source ??= () => deadline.Remaining(clock))(), token)"),
            ("OutStored", "Task.Delay(source(), token)"),
            ("RefWrite", "Task.Delay((source ??= () => deadline.Remaining(clock))(), token)"),
            (
                "LocalFunctionWrite",
                "Task.Delay((source ??= () => deadline.Remaining(clock))(), token)"
            ),
            ("LambdaWrite", "Task.Delay(source(), token)"),
            ("Deconstructed", "Task.Delay((source ??= () => deadline.Remaining(clock))(), token)"),
            ("Aliased", "Task.Delay((source ??= () => deadline.Remaining(clock))(), token)")
        );
    }
}
