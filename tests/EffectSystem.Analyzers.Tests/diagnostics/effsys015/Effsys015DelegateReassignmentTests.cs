using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>factory が受け取った delegate 引数への再代入を経て返る Deadline の同一性の追跡</summary>
public sealed class Effsys015DelegateReassignmentTests
{
    /// <summary>delegate の再代入が factory の戻り値へ到達するかが異なる hop 群</summary>
    private const string ReassignedFactorySource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Overwritten(Deadline deadline, CancellationToken token) =>
                Next(Corrupt(() => deadline)(), token);

            internal static Task OverwrittenViaAlias(Deadline deadline, CancellationToken token)
            {
                var source = Corrupt(() => deadline);
                return Next(source(), token);
            }

            internal static Task OverwrittenThenForwarded(Deadline deadline, CancellationToken token) =>
                Next(Pass(Corrupt(() => deadline))(), token);

            internal static Task Conditional(Deadline deadline, bool flag, CancellationToken token) =>
                Next(Maybe(() => deadline, flag)(), token);

            internal static Task Rebound(Deadline deadline, CancellationToken token) =>
                Next(Rebind(() => default, deadline)(), token);

            internal static Task LateWrite(Deadline deadline, CancellationToken token) =>
                Next(Snapshot(() => deadline)(), token);

            private static Func<Deadline> Corrupt(Func<Deadline> source)
            {
                source = () => default;
                return source;
            }

            private static Func<Deadline> Maybe(Func<Deadline> source, bool flag)
            {
                if (flag)
                    source = () => default;

                return source;
            }

            private static Func<Deadline> Rebind(Func<Deadline> source, Deadline incoming)
            {
                source = () => incoming;
                return source;
            }

            private static Func<Deadline> Snapshot(Func<Deadline> source)
            {
                var kept = source;
                source = () => default;
                return kept;
            }

            private static Func<Deadline> Pass(Func<Deadline> source) => source;

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>再代入後に delegate を呼んで結果を返す helper を使う hop 群</summary>
    private const string InPlaceSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Preserved(Deadline deadline, CancellationToken token) =>
                Next(Reassigned(() => default, deadline), token);

            internal static Task Replaced(Deadline deadline, CancellationToken token) =>
                Next(Overwritten(() => deadline), token);

            private static Deadline Reassigned(Func<Deadline> source, Deadline incoming)
            {
                source = () => incoming;
                return source();
            }

            private static Deadline Overwritten(Func<Deadline> source)
            {
                source = () => default;
                return source();
            }

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>実際の呼出し位置へ到達する delegate の定義だけによる同一性の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_follows_the_reaching_definition_of_a_reassigned_delegate_parameter_in_a_factory()
    {
        var diagnostics = await RunConsumer(ReassignedFactorySource);

        await AssertSites(
            diagnostics,
            "EFFSYS015",
            "Corrupt(() => deadline)()",
            "source()",
            "Pass(Corrupt(() => deadline))()",
            "Maybe(() => deadline, flag)()"
        );
    }

    /// <summary>再代入後の delegate が返す値による同一性の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_follows_a_reassigned_delegate_parameter_invoked_in_place()
    {
        var diagnostics = await RunConsumer(InPlaceSource);

        await AssertSites(diagnostics, "EFFSYS015", "Overwritten(() => deadline)");
    }
}
