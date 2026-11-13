using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>合体代入の式が下流へ渡す Deadline の同一性</summary>
public sealed class Effsys015CoalescingAssignmentTests
{
    /// <summary>欠如し得る Deadline へ受け取った Deadline を合体代入して渡す hop と、既定値を合体代入して渡す hop</summary>
    private const string CoalescingSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Kept(Deadline deadline, bool flag, CancellationToken token)
            {
                Deadline? maybe = flag ? deadline : null;
                return Next(maybe ??= deadline, token);
            }

            internal static Task Defaulted(Deadline deadline, bool flag, CancellationToken token)
            {
                Deadline? maybe = flag ? deadline : null;
                return Next(maybe ??= default, token);
            }

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>代入先の欠如を除いた値と右辺のどちらも受け取った Deadline そのものなら同一性を保ち、右辺が既定値なら保たない判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_joins_the_present_target_and_the_assigned_value_of_a_coalescing_assignment()
    {
        var diagnostics = await RunConsumer(CoalescingSource);

        await AssertSites(diagnostics, "EFFSYS015", "maybe ??= default");
    }
}
