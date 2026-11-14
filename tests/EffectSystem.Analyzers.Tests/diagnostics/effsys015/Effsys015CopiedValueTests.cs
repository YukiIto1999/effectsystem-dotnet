using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>nullable な引数を複写した変数へ合体代入した後に読む Deadline の同一性</summary>
public sealed class Effsys015CopiedValueTests
{
    /// <summary>複写した変数を合体代入で満たす入口と、合体代入が無い入口と、右辺が欠如し得る入口と、合体代入が省略され得る入口と、書換えか再複写で確認が消える入口と、複写元が全て確認される入口と、右辺が既定値の入口群</summary>
    private const string CopySource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Filled(Deadline deadline, Deadline? maybe, CancellationToken token)
            {
                Deadline? copy = maybe;
                copy ??= deadline;
                return Next(copy.GetValueOrDefault(), token);
            }

            internal static Task Plain(Deadline deadline, Deadline? maybe, CancellationToken token)
            {
                Deadline? copy = maybe;
                return Next(copy.GetValueOrDefault(), token);
            }

            internal static Task NullableReplacement(Deadline deadline, Deadline? maybe, Deadline? other, CancellationToken token)
            {
                Deadline? copy = maybe;
                copy ??= other;
                return Next(copy.GetValueOrDefault(), token);
            }

            internal static Task Conditional(Deadline deadline, Deadline? maybe, bool flag, CancellationToken token)
            {
                Deadline? copy = maybe;
                if (flag)
                    copy ??= deadline;

                return Next(copy.GetValueOrDefault(), token);
            }

            internal static Task Looped(Deadline deadline, Deadline? maybe, int count, CancellationToken token)
            {
                Deadline? copy = maybe;
                for (var index = 0; index < count; index++)
                    copy ??= deadline;

                return Next(copy.GetValueOrDefault(), token);
            }

            internal static Task DoLooped(Deadline deadline, Deadline? maybe, int count, CancellationToken token)
            {
                Deadline? copy = maybe;
                do
                {
                    copy ??= deadline;
                } while (--count > 0);

                return Next(copy.GetValueOrDefault(), token);
            }

            internal static Task Overwritten(Deadline deadline, Deadline? maybe, Deadline? other, CancellationToken token)
            {
                Deadline? copy = maybe;
                copy ??= deadline;
                copy = other;
                return Next(copy.GetValueOrDefault(), token);
            }

            internal static Task Recopied(Deadline deadline, Deadline? maybe, CancellationToken token)
            {
                Deadline? copy = maybe;
                copy ??= deadline;
                copy = maybe;
                return Next(copy.GetValueOrDefault(), token);
            }

            internal static Task Chained(Deadline deadline, Deadline? maybe, CancellationToken token)
            {
                Deadline? first = maybe;
                Deadline? second = first;
                second ??= deadline;
                return Next(second.GetValueOrDefault(), token);
            }

            internal static Task Branched(Deadline deadline, Deadline? maybe, Deadline? other, bool flag, CancellationToken token)
            {
                Deadline? copy = flag ? maybe : other;
                copy ??= deadline;
                return Next(copy.GetValueOrDefault(), token);
            }

            internal static Task Selected(Deadline deadline, Deadline? maybe, Deadline? other, int mode, CancellationToken token)
            {
                Deadline? copy = mode switch { 0 => maybe, _ => other };
                copy ??= deadline;
                return Next(copy.GetValueOrDefault(), token);
            }

            internal static Task NullArm(Deadline deadline, Deadline? maybe, bool flag, CancellationToken token)
            {
                Deadline? copy = flag ? maybe : null;
                copy ??= deadline;
                return Next(copy.GetValueOrDefault(), token);
            }

            internal static Task Defaulted(Deadline deadline, Deadline? maybe, CancellationToken token)
            {
                Deadline? copy = maybe;
                copy ??= default;
                return Next(copy.GetValueOrDefault(), token);
            }

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>複写元の欠如が合体代入で全ての経路から消える場合だけ読取りが既定値の代替を含まず、欠如し得る右辺と省略され得る合体代入と零回の反復と書換えと再複写と既定値の右辺は診断が残る判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_keeps_the_fill_of_a_copied_nullable_parameter_only_on_paths_that_ran_it()
    {
        var diagnostics = await RunConsumer(CopySource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS015",
            ("Plain", "copy.GetValueOrDefault()"),
            ("NullableReplacement", "copy.GetValueOrDefault()"),
            ("Conditional", "copy.GetValueOrDefault()"),
            ("Looped", "copy.GetValueOrDefault()"),
            ("Overwritten", "copy.GetValueOrDefault()"),
            ("Recopied", "copy.GetValueOrDefault()"),
            ("Defaulted", "copy.GetValueOrDefault()")
        );
    }
}
