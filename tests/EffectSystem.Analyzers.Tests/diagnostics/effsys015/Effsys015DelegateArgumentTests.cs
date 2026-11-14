using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>callback に渡した実引数の使用に基づく Deadline の同一性の判定</summary>
public sealed class Effsys015DelegateArgumentTests
{
    /// <summary>同じ入力を返す callback と再構築する callback を helper 経由で呼ぶ hop 群</summary>
    private const string ArgumentSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Preserved(Deadline deadline, CancellationToken token) =>
                Next(Apply(current => current, deadline), token);

            internal static Task PreservedByMethodGroup(Deadline deadline, CancellationToken token) =>
                Next(Apply(Keep, deadline), token);

            internal static Task PreservedByCapture(Deadline deadline, CancellationToken token) =>
                Next(Apply(_ => deadline, deadline), token);

            internal static Task PreservedThroughRelay(Deadline deadline, CancellationToken token) =>
                Next(Relay(current => current, deadline), token);

            internal static Task Reconstructed(Deadline deadline, CancellationToken token) =>
                Next(Apply(current => new Deadline(current.At), deadline), token);

            internal static Task Defaulted(Deadline deadline, CancellationToken token) =>
                Next(Apply(_ => default, deadline), token);

            internal static Task Extended(Deadline deadline, CancellationToken token) =>
                Next(Apply(current => current with { At = current.At.AddMinutes(1) }, deadline), token);

            internal static Task RebuiltThroughRelay(Deadline deadline, CancellationToken token) =>
                Next(Relay(current => new Deadline(current.At), deadline), token);

            private static Deadline Apply(Func<Deadline, Deadline> map, Deadline source) => map(source);

            private static Deadline Relay(Func<Deadline, Deadline> map, Deadline source) => Apply(map, source);

            private static Deadline Keep(Deadline source) => source;

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>呼出し先を解決できない callback に受け取った Deadline を渡す hop</summary>
    private const string UnknownSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Unknown(Deadline deadline, Func<Deadline, Deadline> map, CancellationToken token) =>
                Next(Apply(map, deadline), token);

            private static Deadline Apply(Func<Deadline, Deadline> map, Deadline source) => map(source);

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>callback が返す実引数か捕捉した値に基づく Deadline の同一性の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_binds_the_actual_deadline_to_a_callback_invoked_by_a_helper()
    {
        var diagnostics = await RunConsumer(ArgumentSource);

        await AssertSites(
            diagnostics,
            "EFFSYS015",
            "Apply(current => new Deadline(current.At), deadline)",
            "Apply(_ => default, deadline)",
            "Apply(current => current with { At = current.At.AddMinutes(1) }, deadline)",
            "Relay(current => new Deadline(current.At), deadline)"
        );
    }

    /// <summary>追跡できない delegate が返す Deadline を受け取った Deadline そのものとは扱わない判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_does_not_treat_an_unknown_callback_result_as_the_incoming_deadline()
    {
        var diagnostics = await RunConsumer(UnknownSource);

        await AssertSites(diagnostics, "EFFSYS015", "Apply(map, deadline)");
    }
}
