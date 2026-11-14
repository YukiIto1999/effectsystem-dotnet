using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>helper が返した関数が捕捉した delegate 引数を関数の中の local へ複写してから代替へ置き換える入口の Deadline の同一性</summary>
public sealed class Effsys015BoundCaptureTests
{
    /// <summary>捕捉した引数を複写して <c>??</c> と合体代入の式と合体代入の後の読取りで代替へ置き換える関数を返す helper と、入れ子の関数の連鎖で捕捉する helper へ、non-null と null と null かもしれない実引数と追跡できない実引数を渡す入口群と、捕捉した引数を別の関数と参照渡しと作成前の代入と作成後の代入で書き換え得る helper の入口群</summary>
    private const string CaptureSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task CopiedPresent(Deadline deadline, CancellationToken token) =>
                Next(DeferCopied(() => deadline)()(), token);

            internal static Task CopiedNull(Deadline deadline, CancellationToken token) =>
                Next(DeferCopied(null)()(), token);

            internal static Task CopiedMixed(Deadline deadline, bool flag, CancellationToken token) =>
                Next(DeferCopied(flag ? () => deadline : null)()(), token);

            internal static Task CopiedSupplied(Deadline deadline, Func<Deadline>? supplied, CancellationToken token) =>
                Next(DeferCopied(supplied)()(), token);

            internal static Task AssignedPresent(Deadline deadline, CancellationToken token) =>
                Next(DeferAssigned(() => deadline)()(), token);

            internal static Task StoredPresent(Deadline deadline, CancellationToken token) =>
                Next(DeferStored(() => deadline)()(), token);

            internal static Task StoredNull(Deadline deadline, CancellationToken token) =>
                Next(DeferStored(null)()(), token);

            internal static Task ClearedPresent(Deadline deadline, CancellationToken token) =>
                Next(DeferCleared(() => deadline)()(), token);

            internal static Task AliasedPresent(Deadline deadline, CancellationToken token) =>
                Next(DeferAliased(() => deadline)()(), token);

            internal static Task ReassignedPresent(Deadline deadline, CancellationToken token) =>
                Next(DeferReassigned(() => deadline)()(), token);

            internal static Task LateWritePresent(Deadline deadline, CancellationToken token) =>
                Next(DeferLateWrite(() => deadline)()(), token);

            internal static Task NestedPresent(Deadline deadline, CancellationToken token) =>
                Next(DeferNested(() => deadline)()()(), token);

            internal static Task NestedNull(Deadline deadline, CancellationToken token) =>
                Next(DeferNested(null)()()(), token);

            private static Func<Func<Deadline>> DeferCopied(Func<Deadline>? callback) =>
                () =>
                {
                    var copy = callback;
                    return copy ?? (() => default);
                };

            private static Func<Func<Func<Deadline>>> DeferNested(Func<Deadline>? callback) =>
                () =>
                    () =>
                    {
                        var copy = callback;
                        return copy ?? (() => default);
                    };

            private static Func<Func<Deadline>> DeferAssigned(Func<Deadline>? callback) =>
                () =>
                {
                    var copy = callback;
                    return copy ??= () => default;
                };

            private static Func<Func<Deadline>> DeferStored(Func<Deadline>? callback) =>
                () =>
                {
                    var copy = callback;
                    copy ??= () => default;
                    return copy;
                };

            private static Func<Func<Deadline>> DeferCleared(Func<Deadline>? callback)
            {
                Action clear = () => callback = null;
                clear();
                return () =>
                {
                    var copy = callback;
                    return copy ?? (() => default);
                };
            }

            private static Func<Func<Deadline>> DeferAliased(Func<Deadline>? callback)
            {
                Clear(ref callback);
                return () =>
                {
                    var copy = callback;
                    return copy ?? (() => default);
                };
            }

            private static Func<Func<Deadline>> DeferReassigned(Func<Deadline>? callback)
            {
                callback = null;
                return () =>
                {
                    var copy = callback;
                    return copy ?? (() => default);
                };
            }

            private static Func<Func<Deadline>> DeferLateWrite(Func<Deadline>? callback)
            {
                Func<Func<Deadline>> read = () =>
                {
                    var copy = callback;
                    return copy ?? (() => default);
                };
                callback = null;
                return read;
            }

            private static void Clear(ref Func<Deadline>? slot) => slot = null;

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>捕捉した引数が書き換えられず non-null の実引数を束縛していれば、入れ子の関数の連鎖を通しても複写を通して代替の既定値を含まず、null か null かもしれないか追跡できない実引数か、書き換え得る捕捉した引数なら代替が残る判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_keeps_the_bound_presence_of_a_captured_parameter_copied_inside_the_callback()
    {
        var diagnostics = await RunConsumer(CaptureSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS015",
            ("CopiedNull", "DeferCopied(null)()()"),
            ("CopiedMixed", "DeferCopied(flag ? () => deadline : null)()()"),
            ("CopiedSupplied", "DeferCopied(supplied)()()"),
            ("StoredNull", "DeferStored(null)()()"),
            ("ClearedPresent", "DeferCleared(() => deadline)()()"),
            ("AliasedPresent", "DeferAliased(() => deadline)()()"),
            ("ReassignedPresent", "DeferReassigned(() => deadline)()()"),
            ("LateWritePresent", "DeferLateWrite(() => deadline)()()"),
            ("NestedNull", "DeferNested(null)()()()")
        );
    }
}
