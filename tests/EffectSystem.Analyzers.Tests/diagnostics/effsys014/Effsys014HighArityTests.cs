using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.HighArityFixture;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>64 を超える序数の引数を持つ source 上の helper を経た Deadline 由来の遅延の追跡</summary>
public sealed class Effsys014HighArityTests
{
    /// <summary>追跡対象の引数へ Deadline 由来の遅延を渡す呼出しの実引数列</summary>
    private static readonly string DerivedArguments = Arguments("deadline.Remaining(clock)");

    /// <summary>追跡対象の引数へ期限と無関係な上限を渡す呼出しの実引数列</summary>
    private static readonly string OwnArguments = Arguments("own");

    /// <summary>追跡対象の引数を TimeSpan にした helper の引数宣言列</summary>
    private static readonly string TimeSpanParameters = Parameters("TimeSpan");

    /// <summary>追跡対象の引数を timeout へ渡す helper を呼ぶ hop</summary>
    private static readonly string SinkSource = $$"""
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Derived(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Wait({{DerivedArguments}}, token);

            internal static Task Independent(TimeSpan own, CancellationToken token) =>
                Wait({{OwnArguments}}, token);

            private static Task Wait({{TimeSpanParameters}}, CancellationToken token) =>
                Task.Delay(tracked, token);
        }
        """;

    /// <summary>追跡対象の引数を戻り値へ返す helper の結果を timeout へ渡す hop</summary>
    private static readonly string ReturnSource = $$"""
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Derived(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Pass({{DerivedArguments}}), token);

            internal static Task Independent(TimeSpan own, CancellationToken token) =>
                Task.Delay(Pass({{OwnArguments}}), token);

            private static TimeSpan Pass({{TimeSpanParameters}}) => tracked;
        }
        """;

    /// <summary>64 を超える序数の引数から timeout へ渡る helper の呼出し位置の診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_tracks_a_helper_parameter_beyond_the_sixty_fourth_into_a_timeout()
    {
        var diagnostics = await RunConsumer(SinkSource);

        await AssertSites(diagnostics, "EFFSYS014", $"Wait({DerivedArguments}, token)");
    }

    /// <summary>64 を超える序数の引数を戻り値へ返す helper を経た timeout の診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_tracks_a_helper_return_value_beyond_the_sixty_fourth_parameter()
    {
        var diagnostics = await RunConsumer(ReturnSource);

        await AssertSites(diagnostics, "EFFSYS014", $"Task.Delay(Pass({DerivedArguments}), token)");
    }
}
