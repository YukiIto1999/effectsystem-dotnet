using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>到達する定義と helper の戻り値の要約による下流へ渡す Deadline の同一性の判定</summary>
public sealed class Effsys015IdentityFlowTests
{
    /// <summary>引数を再代入した入口と再代入していない入口</summary>
    private const string ReassignedSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static async Task Overwritten(Deadline overwritten, CancellationToken token)
            {
                overwritten = default;
                await Next(overwritten, token);
            }

            internal static async Task Conditional(
                Deadline maybeReplaced, bool flag, TimeProvider clock, CancellationToken token)
            {
                if (flag)
                    maybeReplaced = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                await Next(maybeReplaced, token);
            }

            internal static async Task Extended(Deadline extended, CancellationToken token)
            {
                extended = extended with { At = extended.At.AddMinutes(1) };
                await Next(extended, token);
            }

            internal static async Task CapturedWrite(Deadline captured, CancellationToken token)
            {
                void Reset() => captured = default;
                Reset();
                await Next(captured, token);
            }

            internal static async Task Untouched(Deadline untouched, bool flag, CancellationToken token)
            {
                if (flag)
                    await Next(untouched, token);
                await Next(untouched, token);
            }

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>同一性を返す helper と別の期限や既定値を返す helper</summary>
    private const string HelperSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static async Task Preserved(Deadline deadline, bool flag, CancellationToken token)
            {
                var alias = deadline;
                await Next(Id(deadline), token);
                await Next(Id(Id(alias)), token);
                await Next(Pick(flag, deadline, alias), token);
            }

            internal static async Task Replaced(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                await Next(Fresh(deadline, clock), token);
                await Next(Corrupt(deadline), token);
            }

            private static Deadline Id(Deadline carried) => carried;

            private static Deadline Pick(bool flag, Deadline first, Deadline second) => flag ? first : second;

            private static Deadline Fresh(Deadline carried, TimeProvider clock) =>
                Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));

            private static Deadline Corrupt(Deadline carried)
            {
                carried = default;
                return carried;
            }

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>引数への再代入を書込み前の同一性として扱わない判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_follows_reaching_definitions_of_the_incoming_parameter()
    {
        var diagnostics = await RunConsumer(ReassignedSource);

        await AssertSites(
            diagnostics,
            "EFFSYS015",
            "overwritten",
            "maybeReplaced",
            "extended",
            "captured"
        );
    }

    /// <summary>helper の戻り値の要約が示す同一性の保持と喪失</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_follows_identity_through_helper_return_summaries()
    {
        var diagnostics = await RunConsumer(HelperSource);

        await AssertSites(diagnostics, "EFFSYS015", "Fresh(deadline, clock)", "Corrupt(deadline)");
    }
}
