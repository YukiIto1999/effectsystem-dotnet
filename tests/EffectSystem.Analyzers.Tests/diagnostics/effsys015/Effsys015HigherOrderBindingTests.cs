using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>callback が受け取る callback の呼出し先を実引数の式から束縛して追跡する Deadline の同一性</summary>
public sealed class Effsys015HigherOrderBindingTests
{
    /// <summary>入力を返す callback と再構築する callback を直接と helper と型引数を経て高階 callback へ渡す hop 群</summary>
    private const string SelectionSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static TimeSpan Rebuilt(Deadline deadline)
            {
                Func<Func<Deadline, Deadline>, Deadline, Deadline> apply = (map, value) => map(value);
                return Next(apply(value => new Deadline(), deadline));
            }

            internal static TimeSpan Captured(Deadline deadline, Deadline other)
            {
                Func<Func<Deadline, Deadline>, Deadline, Deadline> apply = (map, value) => map(value);
                return Next(apply(_ => deadline, other));
            }

            internal static TimeSpan RelayedKept(Deadline deadline) =>
                Next(Relay((map, value) => map(value), value => value, deadline));

            internal static TimeSpan RelayedRebuilt(Deadline deadline) =>
                Next(Relay((map, value) => map(value), value => new Deadline(), deadline));

            internal static TimeSpan GenericKept(Deadline deadline) =>
                Next(Pass<Deadline>((map, value) => map(value), value => value, deadline));

            internal static TimeSpan GenericRebuilt(Deadline deadline) =>
                Next(Pass<Deadline>((map, value) => map(value), value => new Deadline(), deadline));

            internal static TimeSpan Unknown(Deadline deadline, Func<Deadline, Deadline> unknownMap) =>
                Next(Relay((map, value) => map(value), unknownMap, deadline));

            private static TimeSpan Next(Deadline deadline) => deadline.Budget;

            private static Deadline Relay(
                Func<Func<Deadline, Deadline>, Deadline, Deadline> run,
                Func<Deadline, Deadline> map,
                Deadline source) => run(map, source);

            private static T Pass<T>(Func<Func<T, T>, T, T> run, Func<T, T> map, T source) => run(map, source);
        }
        """;

    /// <summary>実引数の callback が返す Deadline の由来だけから高階 callback の結果の同一性を判定する検査</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_binds_the_forwarded_callback_that_a_callback_actually_invokes()
    {
        var diagnostics = await RunConsumer(SelectionSource);

        await AssertSites(
            diagnostics,
            "EFFSYS015",
            "apply(value => new Deadline(), deadline)",
            "Relay((map, value) => map(value), value => new Deadline(), deadline)",
            "Pass<Deadline>((map, value) => map(value), value => new Deadline(), deadline)",
            "Relay((map, value) => map(value), unknownMap, deadline)"
        );
    }
}
