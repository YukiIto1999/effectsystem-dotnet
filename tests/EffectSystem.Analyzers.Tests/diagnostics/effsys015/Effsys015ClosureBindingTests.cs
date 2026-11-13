using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>捕捉した callback を持つ一つの closure の呼出しごとと捕捉した書込みの Deadline の同一性</summary>
public sealed class Effsys015ClosureBindingTests
{
    /// <summary>同じ closure を異なる callback で二度呼ぶ hop と helper が捕捉した結果を別の lambda から読む hop</summary>
    private const string ClosureSource = """
        using System;
        using EffectSystem.Domain;
        using Mapper = System.Func<System.Func<EffectSystem.Domain.Deadline, EffectSystem.Domain.Deadline>, EffectSystem.Domain.Deadline, EffectSystem.Domain.Deadline>;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static DateTimeOffset TwoSites(Deadline deadline)
            {
                Mapper apply = (map, value) => map(value);
                var run = Bind(apply);
                _ = Next(run(value => value, deadline));
                return Next(run(value => new Deadline(value.At), deadline));
            }

            internal static DateTimeOffset Captured(Deadline deadline)
            {
                Mapper apply = (map, value) => map(value);
                _ = Next(Hold(apply, value => value, deadline));
                return Next(Hold(apply, value => new Deadline(value.At), deadline));
            }

            private static DateTimeOffset Next(Deadline deadline) => deadline.At;

            private static Mapper Bind(Mapper apply) => (map, value) => apply(map, value);

            private static Deadline Hold(Mapper apply, Func<Deadline, Deadline> map, Deadline input)
            {
                var result = apply(map, input);
                Func<Deadline> read = () => result;
                return read();
            }
        }
        """;

    /// <summary>closure の呼出しごとと捕捉した書込みごとに渡した callback の結果だけから同一性を判定する検査</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_binds_the_callback_of_each_call_of_one_closure()
    {
        var diagnostics = await RunConsumer(ClosureSource);

        await AssertSites(
            diagnostics,
            "EFFSYS015",
            "run(value => new Deadline(value.At), deadline)",
            "Hold(apply, value => new Deadline(value.At), deadline)"
        );
    }
}
