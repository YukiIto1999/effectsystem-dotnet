using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>合体代入の後に読む nullable な Deadline 引数が運ぶ呼出し時の値の同一性</summary>
public sealed class Effsys015CoalescingParameterTests
{
    /// <summary>引数の欠如が合体代入で全ての経路から消える入口と、欠如が残る経路を持つ入口と、反復が零回で欠如が残る入口と一回以上の反復で消える入口と、右辺が受け取った Deadline そのものでない入口と、nullable な delegate 引数へ null と既存の delegate と追跡できない delegate を渡す入口群</summary>
    private const string ParameterSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Stored(Deadline deadline, Deadline? maybe, CancellationToken token)
            {
                maybe ??= deadline;
                return Next(maybe.GetValueOrDefault(), token);
            }

            internal static Task Nulled(Deadline deadline, Deadline? maybe, CancellationToken token)
            {
                maybe = null;
                maybe ??= deadline;
                return Next(maybe.GetValueOrDefault(), token);
            }

            internal static Task Conditional(Deadline deadline, Deadline? maybe, bool flag, CancellationToken token)
            {
                if (flag)
                    maybe ??= deadline;

                return Next(maybe.GetValueOrDefault(), token);
            }

            internal static Task Replaced(Deadline deadline, Deadline? maybe, CancellationToken token)
            {
                maybe ??= default;
                return Next(maybe.GetValueOrDefault(), token);
            }

            internal static Task Looped(Deadline deadline, Deadline? maybe, int count, CancellationToken token)
            {
                for (var index = 0; index < count; index++)
                    maybe ??= deadline;

                return Next(maybe.GetValueOrDefault(), token);
            }

            internal static Task DoLooped(Deadline deadline, Deadline? maybe, int count, CancellationToken token)
            {
                do
                {
                    maybe ??= deadline;
                } while (--count > 0);

                return Next(maybe.GetValueOrDefault(), token);
            }

            internal static Task NullArgument(Deadline deadline, CancellationToken token) =>
                Next(Resolve(null, deadline)(), token);

            internal static Task ReplacedArgument(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? other = () => default;
                return Next(Resolve(other, deadline)(), token);
            }

            internal static Task UnknownArgument(Deadline deadline, Func<Deadline>? supplied, CancellationToken token) =>
                Next(Resolve(supplied, deadline)(), token);

            private static Func<Deadline> Resolve(Func<Deadline>? source, Deadline deadline)
            {
                source ??= () => deadline;
                return source;
            }

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>引数の欠如が全ての経路で置き換わる場合だけ、後続の読取りが欠如の代替の既定値を含まず、null の実引数の欠如は置き換わって残らず、既存の delegate と追跡できない delegate は残る判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_drops_the_absent_incoming_value_only_when_every_path_replaced_it()
    {
        var diagnostics = await RunConsumer(ParameterSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS015",
            ("Conditional", "maybe.GetValueOrDefault()"),
            ("Replaced", "maybe.GetValueOrDefault()"),
            ("Looped", "maybe.GetValueOrDefault()"),
            ("ReplacedArgument", "Resolve(other, deadline)()"),
            ("UnknownArgument", "Resolve(supplied, deadline)()")
        );
    }
}
