using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>高階 callback が実引数をそのまま返す場合の期限の同一性</summary>
public sealed class Effsys015HigherOrderCallbackTests
{
    /// <summary>callback へ渡された既知の恒等 callback による期限の維持の許可</summary>
    /// <returns>期限の置換の診断の不在の確認完了</returns>
    [Test]
    public async Task Effsys015_preserves_identity_through_a_callback_argument_to_a_callback()
    {
        var diagnostics = await RunConsumer(
            """
            using System;
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal static class Host
            {
                internal static DateTimeOffset Next(Deadline deadline) => deadline.At;

                internal static DateTimeOffset Forward(Deadline deadline)
                {
                    Func<Func<Deadline, Deadline>, Deadline, Deadline> apply = (map, value) => map(value);
                    return Next(apply(value => value, deadline));
                }
            }
            """
        );

        await AssertSites(diagnostics, "EFFSYS015");
    }
}
