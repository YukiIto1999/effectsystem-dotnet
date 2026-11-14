using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>delegate 引数を local へ複写してから代替へ置き換える helper を通した Deadline の同一性</summary>
public sealed class Effsys015BoundCopyTests
{
    /// <summary>複写した local の合体代入の式を返す helper と、合体代入の後に複写を読んで返す helper と、複写を重ねて返す helper へ、non-null の実引数と null の実引数と null かもしれない実引数と local の実引数を渡す入口群</summary>
    private const string BoundCopySource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task CopiedPresent(Deadline deadline, CancellationToken token) =>
                Next(ChooseCopied(() => deadline)(), token);

            internal static Task CopiedNull(Deadline deadline, CancellationToken token) =>
                Next(ChooseCopied(null)(), token);

            internal static Task CopiedMixed(Deadline deadline, bool flag, CancellationToken token) =>
                Next(ChooseCopied(flag ? () => deadline : null)(), token);

            internal static Task StoredPresent(Deadline deadline, CancellationToken token) =>
                Next(ChooseStored(() => deadline)(), token);

            internal static Task StoredNull(Deadline deadline, CancellationToken token) =>
                Next(ChooseStored(null)(), token);

            internal static Task StoredMixed(Deadline deadline, bool flag, CancellationToken token) =>
                Next(ChooseStored(flag ? () => deadline : null)(), token);

            internal static Task ChainedPresent(Deadline deadline, CancellationToken token) =>
                Next(ChooseChained(() => deadline)(), token);

            internal static Task ChainedNull(Deadline deadline, CancellationToken token) =>
                Next(ChooseChained(null)(), token);

            internal static Task LocalPresent(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? source = () => deadline;
                return Next(ChooseCopied(source)(), token);
            }

            internal static Task LocalMixed(Deadline deadline, bool flag, CancellationToken token)
            {
                Func<Deadline>? source = flag ? () => deadline : null;
                return Next(ChooseCopied(source)(), token);
            }

            private static Func<Deadline> ChooseCopied(Func<Deadline>? callback)
            {
                var copy = callback;
                return copy ??= () => default;
            }

            private static Func<Deadline> ChooseStored(Func<Deadline>? callback)
            {
                var copy = callback;
                copy ??= () => default;
                return copy;
            }

            private static Func<Deadline> ChooseChained(Func<Deadline>? callback)
            {
                var first = callback;
                var second = first;
                return second ??= () => default;
            }

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>複写元の実引数が null でないと分かる入口だけが代替の既定値を含まず、null の実引数は代替を選び、null かもしれない実引数は代替と実引数の両方を残す判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_selects_the_helper_branch_through_a_copied_local()
    {
        var diagnostics = await RunConsumer(BoundCopySource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS015",
            ("CopiedNull", "ChooseCopied(null)()"),
            ("CopiedMixed", "ChooseCopied(flag ? () => deadline : null)()"),
            ("StoredNull", "ChooseStored(null)()"),
            ("StoredMixed", "ChooseStored(flag ? () => deadline : null)()"),
            ("ChainedNull", "ChooseChained(null)()"),
            ("LocalMixed", "ChooseCopied(source)()")
        );
    }
}
