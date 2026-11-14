using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>複写した local と複写元の引数への書込みの前後での代替の選択と Deadline の同一性</summary>
public sealed class Effsys015BoundCopyWriteTests
{
    /// <summary>non-null の実引数を複写した local を helper が null へ戻す入口と、一部の経路か反復か捕捉した関数か参照渡しで戻され得る入口と、複写元を複写の前に null へ戻す入口と、複写元を複写の後に null へ戻す入口と、null の実引数を複写した local へ helper が代入する入口</summary>
    private const string CopyWriteSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task ResetPresent(Deadline deadline, CancellationToken token) =>
                Next(ChooseReset(() => deadline)(), token);

            internal static Task BranchedPresent(Deadline deadline, bool flag, CancellationToken token) =>
                Next(ChooseBranched(() => deadline, flag)(), token);

            internal static Task LoopedPresent(Deadline deadline, int count, CancellationToken token) =>
                Next(ChooseLooped(() => deadline, count)(), token);

            internal static Task CapturedPresent(Deadline deadline, CancellationToken token) =>
                Next(ChooseCaptured(() => deadline)(), token);

            internal static Task AliasedPresent(Deadline deadline, CancellationToken token) =>
                Next(ChooseAliased(() => deadline)(), token);

            internal static Task SourceResetBefore(Deadline deadline, CancellationToken token) =>
                Next(ChooseSourceResetBefore(() => deadline)(), token);

            internal static Task SourceResetAfter(Deadline deadline, CancellationToken token) =>
                Next(ChooseSourceResetAfter(() => deadline)(), token);

            internal static Task FilledNull(Deadline deadline, CancellationToken token) =>
                Next(ChooseFilled(null, deadline)(), token);

            private static Func<Deadline> ChooseReset(Func<Deadline>? callback)
            {
                var copy = callback;
                copy = null;
                return copy ??= () => default;
            }

            private static Func<Deadline> ChooseBranched(Func<Deadline>? callback, bool flag)
            {
                var copy = callback;
                if (flag)
                    copy = null;

                return copy ??= () => default;
            }

            private static Func<Deadline> ChooseLooped(Func<Deadline>? callback, int count)
            {
                var copy = callback;
                for (var index = 0; index < count; index++)
                    copy = null;

                copy ??= () => default;
                return copy;
            }

            private static Func<Deadline> ChooseCaptured(Func<Deadline>? callback)
            {
                var copy = callback;
                Action clear = () => copy = null;
                clear();
                return copy ??= () => default;
            }

            private static Func<Deadline> ChooseAliased(Func<Deadline>? callback)
            {
                var copy = callback;
                Clear(ref copy);
                return copy ??= () => default;
            }

            private static Func<Deadline> ChooseSourceResetBefore(Func<Deadline>? callback)
            {
                callback = null;
                var copy = callback;
                return copy ??= () => default;
            }

            private static Func<Deadline> ChooseSourceResetAfter(Func<Deadline>? callback)
            {
                var copy = callback;
                callback = null;
                return copy ??= () => default;
            }

            private static Func<Deadline> ChooseFilled(Func<Deadline>? callback, Deadline deadline)
            {
                var copy = callback;
                copy = () => deadline;
                copy ??= () => default;
                return copy;
            }

            private static void Clear(ref Func<Deadline>? slot) => slot = null;

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>複写した local が null へ戻される経路か戻され得る経路を持てば代替が残り、複写元への後の書込みは複写に影響せず、helper が null の実引数を既に満たした場合は代替が選ばれない判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_keeps_the_fallback_when_a_write_can_null_the_copied_local()
    {
        var diagnostics = await RunConsumer(CopyWriteSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS015",
            ("ResetPresent", "ChooseReset(() => deadline)()"),
            ("BranchedPresent", "ChooseBranched(() => deadline, flag)()"),
            ("LoopedPresent", "ChooseLooped(() => deadline, count)()"),
            ("CapturedPresent", "ChooseCaptured(() => deadline)()"),
            ("AliasedPresent", "ChooseAliased(() => deadline)()"),
            ("SourceResetBefore", "ChooseSourceResetBefore(() => deadline)()")
        );
    }
}
