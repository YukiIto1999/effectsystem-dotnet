using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>delegate 引数が null のとき既定値を返す代替へ置き換える helper を通した Deadline の同一性</summary>
public sealed class Effsys015BoundFactoryTests
{
    /// <summary>代替を式として返す helper と <c>??</c> で返す helper と合体代入の後に読んで返す helper の三形へ、non-null の実引数と null の実引数と null かもしれない実引数を渡す入口群</summary>
    private const string BoundFactorySource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task ExpressionPresent(Deadline deadline, CancellationToken token) =>
                Next(ChooseExpression(() => deadline)(), token);

            internal static Task ExpressionNull(Deadline deadline, CancellationToken token) =>
                Next(ChooseExpression(null)(), token);

            internal static Task ExpressionMixed(Deadline deadline, bool flag, CancellationToken token) =>
                Next(ChooseExpression(flag ? () => deadline : null)(), token);

            internal static Task OrdinaryPresent(Deadline deadline, CancellationToken token) =>
                Next(ChooseOrdinary(() => deadline)(), token);

            internal static Task OrdinaryNull(Deadline deadline, CancellationToken token) =>
                Next(ChooseOrdinary(null)(), token);

            internal static Task OrdinaryMixed(Deadline deadline, bool flag, CancellationToken token) =>
                Next(ChooseOrdinary(flag ? () => deadline : null)(), token);

            internal static Task StoredPresent(Deadline deadline, CancellationToken token) =>
                Next(ChooseStored(() => deadline)(), token);

            internal static Task StoredNull(Deadline deadline, CancellationToken token) =>
                Next(ChooseStored(null)(), token);

            internal static Task StoredMixed(Deadline deadline, bool flag, CancellationToken token) =>
                Next(ChooseStored(flag ? () => deadline : null)(), token);

            private static Func<Deadline> ChooseExpression(Func<Deadline>? callback) =>
                callback ??= () => default;

            private static Func<Deadline> ChooseOrdinary(Func<Deadline>? callback) =>
                callback ?? (() => default);

            private static Func<Deadline> ChooseStored(Func<Deadline>? callback)
            {
                callback ??= () => default;
                return callback;
            }

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>実引数が null でないと分かる入口だけが代替の既定値を含まず、null の実引数は代替を選び、null かもしれない実引数は代替と実引数の両方を残す判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_selects_the_helper_branch_from_the_bound_actual_argument()
    {
        var diagnostics = await RunConsumer(BoundFactorySource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS015",
            ("ExpressionNull", "ChooseExpression(null)()"),
            ("ExpressionMixed", "ChooseExpression(flag ? () => deadline : null)()"),
            ("OrdinaryNull", "ChooseOrdinary(null)()"),
            ("OrdinaryMixed", "ChooseOrdinary(flag ? () => deadline : null)()"),
            ("StoredNull", "ChooseStored(null)()"),
            ("StoredMixed", "ChooseStored(flag ? () => deadline : null)()")
        );
    }
}
