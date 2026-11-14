using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>helper の本体が実引数を書き換えた後の代替の選択と Deadline の同一性</summary>
public sealed class Effsys015BoundFactoryOverrideTests
{
    /// <summary>non-null の実引数を helper が null へ戻す入口と、null の実引数を helper が満たす入口と、non-null の実引数を一部の経路だけで null へ戻す入口と、non-null の実引数を参照渡しで書き換えられ得る入口</summary>
    private const string OverrideSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task ResetPresent(Deadline deadline, CancellationToken token) =>
                Next(ChooseReset(() => deadline)(), token);

            internal static Task FilledNull(Deadline deadline, CancellationToken token) =>
                Next(ChooseFilled(null, deadline)(), token);

            internal static Task BranchedPresent(Deadline deadline, bool flag, CancellationToken token) =>
                Next(ChooseBranched(() => deadline, flag)(), token);

            internal static Task AliasedPresent(Deadline deadline, CancellationToken token) =>
                Next(ChooseAliased(() => deadline)(), token);

            private static Func<Deadline> ChooseReset(Func<Deadline>? callback)
            {
                callback = null;
                callback ??= () => default;
                return callback;
            }

            private static Func<Deadline> ChooseFilled(Func<Deadline>? callback, Deadline deadline)
            {
                callback = () => deadline;
                callback ??= () => default;
                return callback;
            }

            private static Func<Deadline> ChooseBranched(Func<Deadline>? callback, bool flag)
            {
                if (flag)
                    callback = null;

                callback ??= () => default;
                return callback;
            }

            private static Func<Deadline> ChooseAliased(Func<Deadline>? callback)
            {
                Clear(ref callback);
                return callback ??= () => default;
            }

            private static void Clear(ref Func<Deadline>? slot) => slot = null;

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>helper が実引数を null へ書き換えるか書き換え得る場合は代替が選ばれ、helper が null の実引数を既に満たした場合は代替が選ばれない判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_lets_a_write_inside_the_helper_override_the_bound_actual_argument()
    {
        var diagnostics = await RunConsumer(OverrideSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS015",
            ("ResetPresent", "ChooseReset(() => deadline)()"),
            ("BranchedPresent", "ChooseBranched(() => deadline, flag)()"),
            ("AliasedPresent", "ChooseAliased(() => deadline)()")
        );
    }
}
