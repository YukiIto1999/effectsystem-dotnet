using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>delegate を保持する代入先への合体代入の式が返す Deadline の同一性</summary>
public sealed class Effsys015CoalescingDelegateTests
{
    /// <summary>合体代入の式を直接呼ぶ hop 群と、helper を通す hop 群と、factory の戻り値にする hop 群</summary>
    private const string DelegateSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Kept(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? source = null;
                return Next((source ??= () => deadline)(), token);
            }

            internal static Task Assigned(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? source = null;
                return Next((source ??= () => default)(), token);
            }

            internal static Task Retained(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? source = () => default;
                return Next((source ??= () => deadline)(), token);
            }

            internal static Task Unknown(Deadline deadline, Func<Deadline>? source, CancellationToken token) =>
                Next((source ??= () => deadline)(), token);

            internal static Task PassedKept(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? source = () => deadline;
                return Next(Pass(source ??= () => deadline)(), token);
            }

            internal static Task PassedAssigned(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? source = null;
                return Next(Pass(source ??= () => default)(), token);
            }

            internal static Task ReturnedKept(Deadline deadline, CancellationToken token) =>
                Next(Keep(deadline)(), token);

            internal static Task ReturnedAssigned(Deadline deadline, CancellationToken token) =>
                Next(Reset(deadline)(), token);

            private static Func<Deadline> Keep(Deadline deadline)
            {
                Func<Deadline>? source = null;
                return source ??= () => deadline;
            }

            private static Func<Deadline> Reset(Deadline deadline)
            {
                Func<Deadline>? source = null;
                return source ??= () => default;
            }

            private static Func<Deadline> Pass(Func<Deadline> source) => source;

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>null の代入先を除いた既存の delegate と右辺の delegate が全て受け取った Deadline を返す場合だけ同一性を保つ判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_joins_the_present_alternatives_of_a_coalescing_assignment_delegate()
    {
        var diagnostics = await RunConsumer(DelegateSource);

        await AssertSites(
            diagnostics,
            "EFFSYS015",
            "(source ??= () => default)()",
            "(source ??= () => deadline)()",
            "(source ??= () => deadline)()",
            "Pass(source ??= () => default)()",
            "Reset(deadline)()"
        );
    }
}
