using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>代替へ置き換える helper を別の helper と factory と local を経て呼ぶ入口の Deadline の同一性</summary>
public sealed class Effsys015BoundFactoryCompositionTests
{
    /// <summary>実引数を helper が転送する入口群と、helper の結果を別の helper へ渡す入口群と、実引数を source の factory が作る入口群と、実引数を local へ保存する入口群</summary>
    private const string CompositionSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task ForwardedPresent(Deadline deadline, CancellationToken token) =>
                Next(Forward(() => deadline)(), token);

            internal static Task ForwardedNull(Deadline deadline, CancellationToken token) =>
                Next(Forward(null)(), token);

            internal static Task NestedPresent(Deadline deadline, CancellationToken token) =>
                Next(Choose(Choose(() => deadline))(), token);

            internal static Task NestedNull(Deadline deadline, CancellationToken token) =>
                Next(Choose(Choose(null))(), token);

            internal static Task FactoryPresent(Deadline deadline, CancellationToken token) =>
                Next(Choose(Capture(deadline))(), token);

            internal static Task FactoryOptional(Deadline deadline, bool flag, CancellationToken token) =>
                Next(Choose(Optional(deadline, flag))(), token);

            internal static Task LocalPresent(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? callback = () => deadline;
                return Next(Choose(callback)(), token);
            }

            internal static Task LocalMixed(Deadline deadline, bool flag, CancellationToken token)
            {
                Func<Deadline>? callback = flag ? () => deadline : null;
                return Next(Choose(callback)(), token);
            }

            private static Func<Deadline> Choose(Func<Deadline>? callback) => callback ??= () => default;

            private static Func<Deadline> Forward(Func<Deadline>? callback) => Choose(callback);

            private static Func<Deadline> Capture(Deadline deadline) => () => deadline;

            private static Func<Deadline>? Optional(Deadline deadline, bool flag) =>
                flag ? () => deadline : null;

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>実引数が転送と入れ子の helper と factory と local を経ても non-null と証明できる入口だけが代替の既定値を含まず、null か null かもしれない実引数と、代替を返した helper の結果は代替を残す判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_follows_the_bound_actual_argument_through_composed_helpers_and_factories()
    {
        var diagnostics = await RunConsumer(CompositionSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS015",
            ("ForwardedNull", "Forward(null)()"),
            ("NestedNull", "Choose(Choose(null))()"),
            ("FactoryOptional", "Choose(Optional(deadline, flag))()"),
            ("LocalMixed", "Choose(callback)()")
        );
    }
}
