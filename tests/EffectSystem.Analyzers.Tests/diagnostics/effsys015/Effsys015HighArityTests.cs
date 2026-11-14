using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.HighArityFixture;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>64 を超える序数の引数を持つ source 上の helper を経た Deadline の置換と同一性の判定</summary>
public sealed class Effsys015HighArityTests
{
    /// <summary>追跡対象の引数へ受け取った Deadline の残り時間を渡す呼出しの実引数列</summary>
    private static readonly string RemainingArguments = Arguments("deadline.Remaining(clock)");

    /// <summary>追跡対象の引数へ期限と無関係な固定の相対時間を渡す呼出しの実引数列</summary>
    private static readonly string FixedArguments = Arguments("TimeSpan.FromSeconds(3)");

    /// <summary>追跡対象の引数へ受け取った Deadline を渡す呼出しの実引数列</summary>
    private static readonly string DeadlineArguments = Arguments("deadline");

    /// <summary>追跡対象の引数を TimeSpan にした helper の引数宣言列</summary>
    private static readonly string TimeSpanParameters = Parameters("TimeSpan");

    /// <summary>追跡対象の引数を Deadline にした helper の引数宣言列</summary>
    private static readonly string DeadlineParameters = Parameters("Deadline");

    /// <summary>追跡対象の相対時間から Deadline を作り直して下流へ渡す helper を呼ぶ hop</summary>
    private static readonly string ReplacementSource = $$"""
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Hidden(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Rebuild({{RemainingArguments}}, clock, token);

            internal static Task Independent(TimeProvider clock, CancellationToken token) =>
                Rebuild({{FixedArguments}}, clock, token);

            private static Task Rebuild({{TimeSpanParameters}}, TimeProvider clock, CancellationToken token) =>
                Next(Deadline.FromBudget(clock, tracked), token);

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>追跡対象の Deadline をそのまま返す helper と書き換えてから返す helper を経て下流へ渡す hop</summary>
    private static readonly string IdentitySource = $$"""
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Preserved(Deadline deadline, CancellationToken token) =>
                Next(Carry({{DeadlineArguments}}), token);

            internal static Task Replaced(Deadline deadline, CancellationToken token) =>
                Next(Corrupt({{DeadlineArguments}}), token);

            private static Deadline Carry({{DeadlineParameters}}) => tracked;

            private static Deadline Corrupt({{DeadlineParameters}})
            {
                tracked = default;
                return tracked;
            }

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>64 を超える序数の相対時間から Deadline を作り直す helper の呼出し位置の診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_follows_a_relative_duration_into_a_helper_parameter_beyond_the_sixty_fourth()
    {
        var diagnostics = await RunConsumer(ReplacementSource);

        await AssertSites(diagnostics, "EFFSYS015", $"Rebuild({RemainingArguments}, clock, token)");
    }

    /// <summary>64 を超える序数の Deadline 引数を返す helper の保持と書き換えの判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_follows_deadline_identity_through_a_helper_parameter_beyond_the_sixty_fourth()
    {
        var diagnostics = await RunConsumer(IdentitySource);

        await AssertSites(diagnostics, "EFFSYS015", $"Corrupt({DeadlineArguments})");
    }
}
