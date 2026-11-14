using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>helper が作った入れ子の関数が捕捉した delegate 引数の実引数による代替の選択と Deadline の同一性</summary>
public sealed class Effsys015BoundFactoryClosureTests
{
    /// <summary>delegate 引数を捕捉して null なら既定値を返す代替へ置き換える関数を返す helper へ、non-null の実引数と null の実引数と null かもしれない実引数を渡す入口群と、捕捉した引数を別の入れ子の関数が null へ書き換え得る helper の入口</summary>
    private const string ClosureSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task DeferredPresent(Deadline deadline, CancellationToken token) =>
                Next(Defer(() => deadline)()(), token);

            internal static Task DeferredNull(Deadline deadline, CancellationToken token) =>
                Next(Defer(null)()(), token);

            internal static Task DeferredMixed(Deadline deadline, bool flag, CancellationToken token) =>
                Next(Defer(flag ? () => deadline : null)()(), token);

            internal static Task ClearedPresent(Deadline deadline, CancellationToken token) =>
                Next(DeferCleared(() => deadline)()(), token);

            private static Func<Func<Deadline>> Defer(Func<Deadline>? callback) =>
                () => callback ?? (() => default);

            private static Func<Func<Deadline>> DeferCleared(Func<Deadline>? callback)
            {
                Action clear = () => callback = null;
                clear();
                return () => callback ?? (() => default);
            }

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>捕捉した引数を書き換える関数が無ければ実引数が代替の選択を決め、書き換え得る関数があれば代替を残す判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_selects_the_closure_branch_from_the_argument_bound_at_creation()
    {
        var diagnostics = await RunConsumer(ClosureSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS015",
            ("DeferredNull", "Defer(null)()()"),
            ("DeferredMixed", "Defer(flag ? () => deadline : null)()()"),
            ("ClearedPresent", "DeferCleared(() => deadline)()()")
        );
    }
}
