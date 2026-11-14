using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>左辺が null かどうかを証明できる <c>??</c> が返す Deadline の同一性</summary>
public sealed class Effsys015NullCoalescingTests
{
    /// <summary>右辺が評価されない入口群と、右辺が評価される入口群と、左辺の欠如が右辺へ置き換わる入口と、左辺を証明できない入口</summary>
    private const string CoalescingSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Present(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? source = () => deadline;
                return Next((source ?? (() => default))(), token);
            }

            internal static Task Mixed(Deadline deadline, bool flag, CancellationToken token)
            {
                Func<Deadline>? source = flag ? () => deadline : null;
                return Next((source ?? (() => deadline))(), token);
            }

            internal static Task Null(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? source = null;
                return Next((source ?? (() => default))(), token);
            }

            internal static Task Unknown(Deadline deadline, Func<Deadline>? source, CancellationToken token) =>
                Next((source ?? (() => deadline))(), token);

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>左辺が null でないと証明できる経路の右辺は評価されず、左辺の欠如は右辺へ置き換わって残らず、証明できない左辺と右辺が評価される経路だけが同一性を失う判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_keeps_identity_through_the_evaluated_alternative_of_a_null_coalescing()
    {
        var diagnostics = await RunConsumer(CoalescingSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS015",
            ("Null", "(source ?? (() => default))()"),
            ("Unknown", "(source ?? (() => deadline))()")
        );
    }
}
