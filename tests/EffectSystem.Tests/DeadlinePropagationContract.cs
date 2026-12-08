using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Domain;

namespace EffectSystem.Tests;

/// <summary>Original absolute deadline through effect composition</summary>
public sealed class DeadlinePropagationContract
{
    /// <summary>Original deadline through successful value composition</summary>
    [Test]
    public async Task Map_Bind_Select_and_SelectMany_forward_the_original_deadline()
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromMinutes(1));
        var observed = new List<Deadline>();
        var effect = Observe<NoRequirements, string>(clock, observed)
            .Map(value => value + 10)
            .Bind(_ => Observe<NoRequirements, string>(clock, observed))
            .Select(value => value * 2)
            .SelectMany(
                _ => Observe<NoRequirements, string>(clock, observed),
                (first, second) => first + second
            );

        var exit = await Run(effect, clock, deadline);

        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 7 }).IsTrue();
        await AssertDeadlines(observed, deadline, 3);
    }

    /// <summary>Original deadline through failure conversion and recovery</summary>
    [Test]
    public async Task MapFailure_and_Recover_forward_the_original_deadline_to_both_branches()
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromMinutes(1));
        var observed = new List<Deadline>();
        var fx = new EffectContext<NoRequirements, string>();
        var effect = Observe<NoRequirements, string>(clock, observed)
            .Bind(_ => fx.Fail<int>("failed"))
            .MapFailure(failure => failure.Length)
            .Recover(_ => Observe<NoRequirements, int>(clock, observed));

        var exit = await Run(effect, clock, deadline);

        await Assert.That(exit is EffectExit<int, int>.Succeeded { Value: 2 }).IsTrue();
        await AssertDeadlines(observed, deadline, 2);
    }

    /// <summary>Original deadline through supplied capability access</summary>
    [Test]
    public async Task Provide_and_Access_forward_the_original_deadline()
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromMinutes(1));
        var observed = new List<Deadline>();
        var effect = new EffectContext<Requirements, string>()
            .Access(requirements =>
                Observe<NoRequirements, string>(clock, observed)
                    .Map(value => value + requirements.Value)
            )
            .Provide(new Requirements(7));

        var exit = await Run(effect, clock, deadline);

        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 8 }).IsTrue();
        await AssertDeadlines(observed, deadline, 1);
    }

    /// <summary>One absolute deadline across a sequential collection</summary>
    [Test]
    public async Task Traverse_forwards_the_original_deadline_to_every_element()
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromMinutes(1));
        var observed = new List<Deadline>();
        var effect = new EffectContext<NoRequirements, string>().Traverse(
            [1, 2, 3],
            _ => Observe<NoRequirements, string>(clock, observed)
        );

        var exit = await Run(effect, clock, deadline);

        await Assert
            .That(exit is EffectExit<string, IReadOnlyList<int>>.Succeeded { Value: [1, 2, 3] })
            .IsTrue();
        await AssertDeadlines(observed, deadline, 3);
    }

    /// <summary>One absolute deadline across a concurrent collection</summary>
    [Test]
    public async Task TraverseConcurrent_forwards_the_original_deadline_to_every_element()
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromMinutes(1));
        var observed = new List<Deadline>();
        var effect = new EffectContext<NoRequirements, string>().TraverseConcurrent(
            [1, 2, 3],
            2,
            _ => Observe<NoRequirements, string>(clock, observed)
        );

        var exit = await Run(effect, clock, deadline);

        await Assert
            .That(exit is EffectExit<string, IReadOnlyList<int>>.Succeeded { Value.Count: 3 })
            .IsTrue();
        await AssertDeadlines(observed, deadline, 3);
    }

    /// <summary>Original deadline despite widening the impossible failure type</summary>
    [Test]
    public async Task WidenFailure_forwards_the_original_deadline()
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromMinutes(1));
        var observed = new List<Deadline>();
        var effect = Observe<NoRequirements, Never>(clock, observed)
            .WidenFailure(new EffectContext<Requirements, string>());

        var exit = await Run(effect, clock, deadline);

        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 1 }).IsTrue();
        await AssertDeadlines(observed, deadline, 1);
    }

    /// <summary>Deadline observation after elapsed time within composition</summary>
    /// <typeparam name="TRequirements">Requirements retained by the observation</typeparam>
    /// <typeparam name="TFailure">Failure type retained by the observation</typeparam>
    /// <param name="clock">Clock advanced during every observation</param>
    /// <param name="observed">Original deadline observations in execution order</param>
    /// <returns>Effect returning its observation position</returns>
    private static Effect<TRequirements, TFailure, int> Observe<TRequirements, TFailure>(
        ManualTimeProvider clock,
        List<Deadline> observed
    )
        where TRequirements : IEffectRequirements =>
        new EffectContext<TRequirements, TFailure>().Try(
            (_, deadline, _) =>
            {
                observed.Add(deadline);
                clock.Advance(TimeSpan.FromSeconds(1));
                return new ValueTask<int>(observed.Count);
            },
            _ => throw new InvalidOperationException()
        );

    /// <summary>Composition execution under the original clock and deadline</summary>
    /// <typeparam name="TFailure">Composed failure type</typeparam>
    /// <typeparam name="TValue">Composed success type</typeparam>
    /// <param name="effect">Composed description under test</param>
    /// <param name="clock">Clock shared with all observations</param>
    /// <param name="deadline">Absolute execution deadline</param>
    /// <returns>Runtime classified completion</returns>
    private static ValueTask<EffectExit<TFailure, TValue>> Run<TFailure, TValue>(
        Effect<NoRequirements, TFailure, TValue> effect,
        ManualTimeProvider clock,
        Deadline deadline
    ) =>
        new EffectRuntime<NoRequirements>(
            NoRequirements.Shared,
            clock,
            new RecordingDeadlineDiagnostics()
        ).Run(effect, deadline, _ => throw new InvalidOperationException(), CancellationToken.None);

    /// <summary>Exact original deadline at every expected observation</summary>
    /// <param name="observed">Recorded composition inputs</param>
    /// <param name="deadline">Original runtime input</param>
    /// <param name="count">Required number of observations</param>
    /// <returns>Completion of propagation assertions</returns>
    private static async Task AssertDeadlines(List<Deadline> observed, Deadline deadline, int count)
    {
        await Assert.That(observed.Count).IsEqualTo(count);
        await Assert.That(observed.All(value => value == deadline)).IsTrue();
    }

    /// <summary>Capability value supplied through Provide</summary>
    /// <param name="Value">Value consumed by Access</param>
    private sealed record Requirements(int Value) : IEffectRequirements;
}
