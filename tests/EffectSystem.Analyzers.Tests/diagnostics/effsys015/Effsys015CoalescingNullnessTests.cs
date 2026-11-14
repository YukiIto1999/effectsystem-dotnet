using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>合体代入の後に読む代入先が運ぶ Deadline の同一性</summary>
public sealed class Effsys015CoalescingNullnessTests
{
    /// <summary>delegate と nullable な Deadline のそれぞれを合体代入で満たした後に読む入口群と、右辺が評価されない入口群と、右辺が評価され得る入口群</summary>
    private const string NullnessSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task NullStored(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? source = null;
                source ??= () => deadline;
                return Next(source(), token);
            }

            internal static Task MixedStored(Deadline deadline, bool flag, CancellationToken token)
            {
                Func<Deadline>? source = flag ? () => deadline : null;
                source ??= () => deadline;
                return Next(source(), token);
            }

            internal static Task PresentStored(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? source = () => deadline;
                source ??= () => default;
                return Next(source(), token);
            }

            internal static Task PresentDirect(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? source = () => deadline;
                return Next((source ??= () => default)(), token);
            }

            internal static Task ReplacedStored(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? source = null;
                source ??= () => default;
                return Next(source(), token);
            }

            internal static Task MixedReplaced(Deadline deadline, bool flag, CancellationToken token)
            {
                Func<Deadline>? source = flag ? () => deadline : null;
                source ??= () => default;
                return Next(source(), token);
            }

            internal static Task UnknownStored(Deadline deadline, Func<Deadline>? source, CancellationToken token)
            {
                source ??= () => deadline;
                return Next(source(), token);
            }

            internal static Task NullScalar(Deadline deadline, CancellationToken token)
            {
                Deadline? maybe = null;
                maybe ??= deadline;
                return Next(maybe.GetValueOrDefault(), token);
            }

            internal static Task MixedScalar(Deadline deadline, bool flag, CancellationToken token)
            {
                Deadline? maybe = flag ? deadline : null;
                maybe ??= deadline;
                return Next(maybe.GetValueOrDefault(), token);
            }

            internal static Task PresentScalar(Deadline deadline, CancellationToken token)
            {
                Deadline? maybe = deadline;
                maybe ??= default;
                return Next(maybe.GetValueOrDefault(), token);
            }

            internal static Task ReplacedScalar(Deadline deadline, CancellationToken token)
            {
                Deadline? maybe = null;
                maybe ??= default;
                return Next(maybe.GetValueOrDefault(), token);
            }

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>null の代入先を除いた既存の値と右辺が全て受け取った Deadline そのものの場合だけ、代入後の読取りが同一性を保つ判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_keeps_identity_through_reads_after_a_coalescing_assignment_fills_the_target()
    {
        var diagnostics = await RunConsumer(NullnessSource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS015",
            ("ReplacedStored", "source()"),
            ("MixedReplaced", "source()"),
            ("UnknownStored", "source()"),
            ("ReplacedScalar", "maybe.GetValueOrDefault()")
        );
    }
}
