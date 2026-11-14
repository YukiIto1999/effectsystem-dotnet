using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>複数の helper を経ても選ばれた callback の結果だけから判定する Deadline の同一性</summary>
public sealed class Effsys015ComposedBindingTests
{
    /// <summary>再構築する callback と helper が作る callback と使われない結果を複数の helper を経て高階 callback へ渡す hop 群</summary>
    private const string ComposedSource = """
        using System;
        using EffectSystem.Domain;
        using Mapper = System.Func<System.Func<EffectSystem.Domain.Deadline, EffectSystem.Domain.Deadline>, EffectSystem.Domain.Deadline, EffectSystem.Domain.Deadline>;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static DateTimeOffset ComposedRebuilt(Deadline deadline)
            {
                Mapper apply = (map, value) => map(value);
                return Next(Outer(apply, value => new Deadline(value.At), deadline));
            }

            internal static DateTimeOffset LiteralKept(Deadline deadline)
            {
                Mapper apply = (map, value) => map(value);
                return Next(KeepOuter(apply, deadline));
            }

            internal static DateTimeOffset LiteralRebuilt(Deadline deadline)
            {
                Mapper apply = (map, value) => map(value);
                return Next(RebuildOuter(apply, deadline));
            }

            internal static DateTimeOffset FirstKept(Deadline deadline)
            {
                Mapper apply = (map, value) => map(value);
                return Next(WrapFirst(apply, value => value, value => new Deadline(value.At), deadline));
            }

            internal static DateTimeOffset SecondKept(Deadline deadline)
            {
                Mapper apply = (map, value) => map(value);
                return Next(WrapSecond(apply, value => value, value => new Deadline(value.At), deadline));
            }

            private static DateTimeOffset Next(Deadline deadline) => deadline.At;

            private static Deadline Outer(Mapper run, Func<Deadline, Deadline> map, Deadline input) => Middle(run, map, input);

            private static Deadline Middle(Mapper run, Func<Deadline, Deadline> map, Deadline input) => Inner(run, map, input);

            private static Deadline Inner(Mapper run, Func<Deadline, Deadline> map, Deadline input) => run(map, input);

            private static Deadline KeepOuter(Mapper run, Deadline input) => KeepInner(run, input);

            private static Deadline KeepInner(Mapper run, Deadline input) => run(item => item, input);

            private static Deadline RebuildOuter(Mapper run, Deadline input) => RebuildInner(run, input);

            private static Deadline RebuildInner(Mapper run, Deadline input) => run(item => new Deadline(item.At), input);

            private static Deadline WrapFirst(
                Mapper run,
                Func<Deadline, Deadline> first,
                Func<Deadline, Deadline> second,
                Deadline input) => KeepFirst(run, first, second, input);

            private static Deadline WrapSecond(
                Mapper run,
                Func<Deadline, Deadline> first,
                Func<Deadline, Deadline> second,
                Deadline input) => KeepSecond(run, first, second, input);

            private static Deadline KeepFirst(
                Mapper run,
                Func<Deadline, Deadline> first,
                Func<Deadline, Deadline> second,
                Deadline input)
            {
                var kept = run(first, input);
                _ = run(second, input);
                return kept;
            }

            private static Deadline KeepSecond(
                Mapper run,
                Func<Deadline, Deadline> first,
                Func<Deadline, Deadline> second,
                Deadline input)
            {
                _ = run(first, input);
                return run(second, input);
            }
        }
        """;

    /// <summary>三段の helper を経て再構築した結果と使われない結果と helper が作る callback が同一性へ及ぶかの判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_binds_callbacks_through_nested_helper_layers_per_selected_result()
    {
        var diagnostics = await RunConsumer(ComposedSource);

        await AssertSites(
            diagnostics,
            "EFFSYS015",
            "Outer(apply, value => new Deadline(value.At), deadline)",
            "RebuildOuter(apply, deadline)",
            "WrapSecond(apply, value => value, value => new Deadline(value.At), deadline)"
        );
    }
}
