using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>helper の合成を経る高階 callback の期限の同一性</summary>
public sealed class Effsys015HigherOrderCompositionTests
{
    /// <summary>複数の helper を経て呼ぶ恒等 callback による期限の維持の許可</summary>
    /// <returns>期限の置換の診断の不在の確認完了</returns>
    [Test]
    public async Task Effsys015_preserves_callback_identity_through_composed_helpers()
    {
        var diagnostics = await RunConsumer(
            """
            using System;
            using EffectSystem.Domain;
            using Mapper = System.Func<System.Func<EffectSystem.Domain.Deadline, EffectSystem.Domain.Deadline>, EffectSystem.Domain.Deadline, EffectSystem.Domain.Deadline>;
            namespace Probe.Infrastructure;
            internal static class Host
            {
                internal static DateTimeOffset Next(Deadline deadline) => deadline.At;
                internal static Deadline Apply(Mapper apply, Func<Deadline, Deadline> map, Deadline value) => apply(map, value);
                internal static Deadline Bridge(Mapper apply, Func<Deadline, Deadline> map, Deadline value) => Apply(apply, map, value);
                internal static Deadline Relay(Mapper apply, Func<Deadline, Deadline> map, Deadline value) => Bridge(apply, map, value);
                internal static DateTimeOffset Forward(Deadline deadline)
                {
                    Mapper apply = (map, value) => map(value);
                    return Next(Relay(apply, value => value, deadline));
                }
            }
            """
        );
        await AssertSites(diagnostics, "EFFSYS015");
    }

    /// <summary>factory が返す callback と捕捉した結果の呼出しごとの期限の同一性の判定</summary>
    /// <param name="factoryBody">callback と結果を捕捉する factory の本体</param>
    /// <returns>再構築する callback の結果だけの診断の確認完了</returns>
    [Test]
    [Arguments("return () => apply(map, value);")]
    [Arguments("var result = apply(map, value); return () => result;")]
    [Arguments(
        "Func<Func<Deadline, Deadline>, Deadline, Func<Deadline>> bind = (selected, input) => () => apply(selected, input); return bind(map, value);"
    )]
    public async Task Effsys015_preserves_factory_callback_environments(string factoryBody)
    {
        var diagnostics = await RunConsumer(
            $$"""
            using System;
            using EffectSystem.Domain;
            using Mapper = System.Func<System.Func<EffectSystem.Domain.Deadline, EffectSystem.Domain.Deadline>, EffectSystem.Domain.Deadline, EffectSystem.Domain.Deadline>;
            namespace Probe.Infrastructure;
            internal static class Host
            {
                private static DateTimeOffset Next(Deadline deadline) => deadline.At;
                private static Func<Deadline> Factory(Mapper apply, Func<Deadline, Deadline> map, Deadline value)
                {
                    {{factoryBody}}
                }
                private static Func<Deadline> Wrapper(Mapper apply, Func<Deadline, Deadline> map, Deadline value) =>
                    Factory(apply, map, value);
                internal static DateTimeOffset Forward(Deadline deadline)
                {
                    Mapper apply = (map, value) => map(value);
                    var kept = Wrapper(apply, value => value, deadline);
                    var rebuilt = Wrapper(apply, value => new Deadline(value.At), deadline);
                    _ = Next(kept());
                    return Next(rebuilt());
                }
            }
            """
        );
        await AssertSites(diagnostics, "EFFSYS015", "rebuilt()");
    }
}
