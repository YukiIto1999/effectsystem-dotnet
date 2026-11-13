using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>受け取った Deadline の下流への同一性の保持</summary>
public sealed class Effsys015ForwardingTests
{
    /// <summary>別名、条件選択、既知の delegate、callback、入口での新規生成に対する診断の非発火</summary>
    /// <returns>診断数の比較完了</returns>
    [Test]
    public async Task Effsys015_allows_the_same_deadline_through_aliases_conditionals_delegates_and_boundaries()
    {
        var diagnostics = await RunConsumer(
            """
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
                    var chosen = flag ? deadline : alias;
                    await Next(deadline, token);
                    await Next(alias, token);
                    await Next(chosen, token);
                    await Next(flag ? deadline : alias, token);
                    Func<Deadline, CancellationToken, Task> forward = Next;
                    await forward(deadline, token);
                    Func<Task> deferred = () => Next(deadline, token);
                    await deferred();
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                }

                internal static Task Boundary(TimeProvider clock, CancellationToken token) =>
                    Next(Deadline.FromBudget(clock, TimeSpan.FromSeconds(1)), token);

                internal static Effect<NoRequirements, string, int> Create(EffectContext<NoRequirements, string> context) =>
                    context.Try<int>(
                        async (_, callbackDeadline, token) =>
                        {
                            await Next(callbackDeadline, token);
                            return 1;
                        },
                        _ => "failed");

                private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id is "EFFSYS014" or "EFFSYS015"))
            .IsEqualTo(0);
    }

    /// <summary>再構築、新規生成、default、with、別の Deadline への置換に対する診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_rejects_replacing_the_incoming_deadline_in_a_downstream_argument()
    {
        var diagnostics = await RunConsumer(
            """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using EffectSystem.Domain;

            namespace Shop.Infrastructure;

            internal sealed class Gateway
            {
                private readonly Deadline _stored;

                internal async Task Replaced(Deadline deadline, TimeProvider clock, CancellationToken token)
                {
                    await Next(new Deadline(deadline.At), token);
                    await Next(Deadline.FromBudget(clock, TimeSpan.FromSeconds(1)), token);
                    await Next(Deadline.FromBudget(clock, deadline.Remaining(clock)), token);
                    await Next(default, token);
                    await Next(deadline with { At = deadline.At.AddSeconds(-1) }, token);
                    await Next(_stored, token);
                    await Next(Fixed(clock), token);
                }

                internal Effect<NoRequirements, string, int> Create(
                    EffectContext<NoRequirements, string> context, TimeProvider clock) =>
                    context.Try<int>(
                        async (_, callbackDeadline, token) =>
                        {
                            await Next(callbackDeadline, token);
                            await Next(Deadline.FromBudget(clock, TimeSpan.FromSeconds(1)), token);
                            return 1;
                        },
                        _ => "failed");

                private static Deadline Fixed(TimeProvider clock) => Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));

                private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
            }
            """
        );

        await AssertSites(
            diagnostics,
            "EFFSYS015",
            "new Deadline(deadline.At)",
            "Deadline.FromBudget(clock, TimeSpan.FromSeconds(1))",
            "Deadline.FromBudget(clock, deadline.Remaining(clock))",
            "default",
            "deadline with { At = deadline.At.AddSeconds(-1) }",
            "_stored",
            "Fixed(clock)",
            "Deadline.FromBudget(clock, TimeSpan.FromSeconds(1))"
        );
    }

    /// <summary>相対時間へ落として helper と既知の delegate で再構築する経路に対する診断</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_follows_relative_durations_into_source_visible_helpers_and_delegates()
    {
        var diagnostics = await RunConsumer(
            """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using EffectSystem.Domain;

            namespace Shop.Infrastructure;

            internal static class Gateway
            {
                private static readonly Func<TimeSpan, TimeProvider, CancellationToken, Task> Degrade =
                    (relative, clock, token) => Next(Deadline.FromBudget(clock, relative), token);

                internal static async Task Hidden(Deadline deadline, TimeProvider clock, CancellationToken token)
                {
                    await Rebuild(deadline.Remaining(clock), clock, token);
                    await Degrade(deadline.Remaining(clock), clock, token);
                }

                internal static Task Independent(TimeProvider clock, CancellationToken token) =>
                    Rebuild(TimeSpan.FromSeconds(3), clock, token);

                private static Task Rebuild(TimeSpan remaining, TimeProvider clock, CancellationToken token) =>
                    Next(Deadline.FromBudget(clock, remaining), token);

                private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
            }
            """
        );

        await AssertSites(
            diagnostics,
            "EFFSYS015",
            "Rebuild(deadline.Remaining(clock), clock, token)",
            "Degrade(deadline.Remaining(clock), clock, token)"
        );
    }
}
