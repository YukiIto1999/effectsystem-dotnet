using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>null の実引数のとき右辺が必ず評価され、右辺が書く別の local の値が結果になる helper を通した Deadline の同一性</summary>
public sealed class Effsys015BoundNullTests
{
    /// <summary>複写した local への <c>??</c> と合体代入と引数への <c>??</c> が右辺で別の local を書く helper へ、null と non-null と null かもしれない実引数を渡す入口群と、実引数が null か non-null かの経路を合流させてから合体代入する helper へ、null と non-null と null かもしれない実引数を渡す入口群</summary>
    private const string BoundNullSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task CopyNull(Deadline deadline, CancellationToken token) =>
                Next(ChooseCopy(null, deadline)(), token);

            internal static Task CopyPresent(Deadline deadline, CancellationToken token) =>
                Next(ChooseCopy(() => deadline, deadline)(), token);

            internal static Task CopyMixed(Deadline deadline, bool flag, CancellationToken token) =>
                Next(ChooseCopy(flag ? () => deadline : null, deadline)(), token);

            internal static Task AssignedNull(Deadline deadline, CancellationToken token) =>
                Next(ChooseAssigned(null, deadline)(), token);

            internal static Task AssignedPresent(Deadline deadline, CancellationToken token) =>
                Next(ChooseAssigned(() => deadline, deadline)(), token);

            internal static Task AssignedMixed(Deadline deadline, bool flag, CancellationToken token) =>
                Next(ChooseAssigned(flag ? () => deadline : null, deadline)(), token);

            internal static Task DirectNull(Deadline deadline, CancellationToken token) =>
                Next(ChooseDirect(null, deadline)(), token);

            internal static Task DirectPresent(Deadline deadline, CancellationToken token) =>
                Next(ChooseDirect(() => deadline, deadline)(), token);

            internal static Task DirectMixed(Deadline deadline, bool flag, CancellationToken token) =>
                Next(ChooseDirect(flag ? () => deadline : null, deadline)(), token);

            internal static Task JoinedNull(Deadline deadline, bool flag, CancellationToken token) =>
                Next(ChooseJoined(null, flag, deadline)(), token);

            internal static Task JoinedPresent(Deadline deadline, bool flag, CancellationToken token) =>
                Next(ChooseJoined(() => deadline, flag, deadline)(), token);

            internal static Task JoinedMixed(Deadline deadline, bool flag, CancellationToken token) =>
                Next(ChooseJoined(flag ? () => deadline : null, flag, deadline)(), token);

            internal static Task FilledNull(Deadline deadline, bool flag, CancellationToken token) =>
                Next(ChooseFilled(null, flag, deadline)(), token);

            internal static Task CopyFilledNull(Deadline deadline, bool flag, CancellationToken token) =>
                Next(ChooseCopyFilled(null, flag, deadline)(), token);

            private static Func<Deadline> ChooseCopy(Func<Deadline>? callback, Deadline deadline)
            {
                var copy = callback;
                Func<Deadline> result = () => default;
                _ = copy ?? (result = () => deadline);
                return result;
            }

            private static Func<Deadline> ChooseAssigned(Func<Deadline>? callback, Deadline deadline)
            {
                var copy = callback;
                Func<Deadline> result = () => default;
                copy ??= (result = () => deadline);
                return result;
            }

            private static Func<Deadline> ChooseDirect(Func<Deadline>? callback, Deadline deadline)
            {
                Func<Deadline> result = () => default;
                _ = callback ?? (result = () => deadline);
                return result;
            }

            private static Func<Deadline> ChooseJoined(Func<Deadline>? callback, bool flag, Deadline deadline)
            {
                if (flag)
                    callback = () => deadline;

                callback ??= () => default;
                return callback;
            }

            private static Func<Deadline> ChooseFilled(Func<Deadline>? callback, bool flag, Deadline deadline)
            {
                if (flag)
                    callback = () => deadline;

                callback ??= () => deadline;
                return callback;
            }

            private static Func<Deadline> ChooseCopyFilled(Func<Deadline>? callback, bool flag, Deadline deadline)
            {
                var copy = callback;
                if (flag)
                    copy = () => deadline;

                copy ??= () => deadline;
                return copy;
            }

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>null の実引数は右辺が必ず評価されて右辺が書いた local だけが結果になり、non-null の実引数は右辺が評価されず初期の既定値が結果に残り、null かもしれない実引数は両方が残り、null と non-null の経路を合流させた引数は null かもしれないとして代替が残り、null の経路が代替で満たされても同一性を保つ判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_keeps_the_right_side_writes_that_a_bound_null_argument_must_execute()
    {
        var diagnostics = await RunConsumer(BoundNullSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS015",
            ("CopyPresent", "ChooseCopy(() => deadline, deadline)()"),
            ("CopyMixed", "ChooseCopy(flag ? () => deadline : null, deadline)()"),
            ("AssignedPresent", "ChooseAssigned(() => deadline, deadline)()"),
            ("AssignedMixed", "ChooseAssigned(flag ? () => deadline : null, deadline)()"),
            ("DirectPresent", "ChooseDirect(() => deadline, deadline)()"),
            ("DirectMixed", "ChooseDirect(flag ? () => deadline : null, deadline)()"),
            ("JoinedNull", "ChooseJoined(null, flag, deadline)()"),
            ("JoinedMixed", "ChooseJoined(flag ? () => deadline : null, flag, deadline)()")
        );
    }
}
