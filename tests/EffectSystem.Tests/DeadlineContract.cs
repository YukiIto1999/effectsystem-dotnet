using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>Monotonic deadline construction and signed remaining duration</summary>
public sealed class DeadlineContract
{
    /// <summary>Budget retained as given at the supplied monotonic instant</summary>
    /// <param name="ticks">Positive or expired budget in ticks</param>
    [Test]
    [Arguments(-1L)]
    [Arguments(0L)]
    [Arguments(1L)]
    [Arguments(86400000000000L)]
    public async Task FromBudget_keeps_the_budget_without_clamping(long ticks)
    {
        var clock = new ManualTimeProvider();
        var budget = TimeSpan.FromTicks(ticks);
        var deadline = Deadline.FromBudget(clock, budget);

        await Assert.That(deadline.Budget).IsEqualTo(budget);
        await Assert.That(deadline.Remaining(clock)).IsEqualTo(budget);
    }

    /// <summary>Signed remainder after monotonic movement up to and past the deadline</summary>
    [Test]
    public async Task Remaining_subtracts_monotonic_elapsed_time_without_mutating_the_deadline()
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(10));
        clock.Advance(TimeSpan.FromSeconds(4));
        await Assert.That(deadline.Remaining(clock)).IsEqualTo(TimeSpan.FromSeconds(6));
        clock.Advance(TimeSpan.FromSeconds(6));
        await Assert.That(deadline.Remaining(clock)).IsEqualTo(TimeSpan.Zero);
        clock.Advance(TimeSpan.FromTicks(1));
        await Assert.That(deadline.Remaining(clock)).IsEqualTo(TimeSpan.FromTicks(-1));
        await Assert.That(deadline.Budget).IsEqualTo(TimeSpan.FromSeconds(10));
    }

    /// <summary>Deadline created after the clock already ran keeps its full budget and subtracts only later movement</summary>
    /// <param name="frequency">Timestamps per second</param>
    [Test]
    [Arguments(19L)]
    [Arguments(1_000_000L)]
    [Arguments(1_000_000_000L)]
    [Arguments(TimeSpan.TicksPerSecond)]
    public async Task Remaining_counts_from_the_timestamp_observed_at_creation(long frequency)
    {
        var clock = new ScriptedTimestampProvider(frequency, 1000 * frequency);
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(10));
        var atCreation = deadline.Remaining(clock);
        clock.Timestamp += 4 * frequency;

        await Assert.That(atCreation).IsEqualTo(TimeSpan.FromSeconds(10));
        await Assert.That(deadline.Remaining(clock)).IsEqualTo(TimeSpan.FromSeconds(6));
    }

    /// <summary>Exact expiry at the timestamp that completes the budget, with the true remainder rounded up to a tick</summary>
    /// <param name="frequency">Timestamps per second</param>
    /// <param name="beforeTicks">Remainder one timestamp before the deadline</param>
    /// <param name="afterTicks">Remainder one timestamp after the deadline</param>
    [Test]
    [Arguments(19L, 526_316L, -526_315L)]
    [Arguments(1_000_000L, 10L, -10L)]
    [Arguments(1_000_000_000L, 1L, 0L)]
    [Arguments(TimeSpan.TicksPerSecond, 1L, -1L)]
    public async Task Remaining_reaches_zero_exactly_at_the_deadline(
        long frequency,
        long beforeTicks,
        long afterTicks
    )
    {
        var start = 7 * frequency + 3;
        var clock = new ScriptedTimestampProvider(frequency, start);
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
        clock.Timestamp = start + frequency - 1;
        var before = deadline.Remaining(clock);
        clock.Timestamp = start + frequency;
        var at = deadline.Remaining(clock);
        clock.Timestamp = start + frequency + 1;
        var after = deadline.Remaining(clock);

        await Assert.That(before).IsEqualTo(TimeSpan.FromTicks(beforeTicks));
        await Assert.That(at).IsEqualTo(TimeSpan.Zero);
        await Assert.That(after).IsEqualTo(TimeSpan.FromTicks(afterTicks));
    }

    /// <summary>Maximum budget measured exactly around its expiry and past the range of the elapsed ticks</summary>
    /// <param name="frequency">Timestamps per second</param>
    /// <param name="start">Timestamp at creation</param>
    /// <param name="now">Timestamp at the observation</param>
    /// <param name="expectedTicks">Exact remainder, or the negation-safe bound for an unrepresentable overrun</param>
    [Test]
    [Arguments(1_000_000L, 0L, 922_337_203_685_477_580L, 7L)]
    [Arguments(1_000_000L, 0L, 922_337_203_685_477_581L, -3L)]
    [Arguments(1_000_000L, 0L, 1_000_000_000_000_000_000L, -776_627_963_145_224_193L)]
    [Arguments(TimeSpan.TicksPerSecond, 0L, long.MaxValue - 1, 1L)]
    [Arguments(TimeSpan.TicksPerSecond, 0L, long.MaxValue, 0L)]
    [Arguments(TimeSpan.TicksPerSecond, -1L, long.MaxValue, -1L)]
    [Arguments(1L, long.MinValue, long.MaxValue, -long.MaxValue)]
    public async Task Remaining_of_the_maximum_budget_expires_exactly(
        long frequency,
        long start,
        long now,
        long expectedTicks
    )
    {
        var clock = new ScriptedTimestampProvider(frequency, start);
        var deadline = Deadline.FromBudget(clock, TimeSpan.MaxValue);
        clock.Timestamp = now;

        await Assert.That(deadline.Remaining(clock)).IsEqualTo(TimeSpan.FromTicks(expectedTicks));
    }

    /// <summary>Backward timestamp steps of a non-monotonic clock lengthen the remainder up to the TimeSpan range</summary>
    /// <param name="frequency">Timestamps per second</param>
    /// <param name="start">Timestamp at creation</param>
    /// <param name="now">Earlier timestamp at the observation</param>
    /// <param name="expectedTicks">Remainder lengthened by the backward step, or <see cref="TimeSpan.MaxValue" /> beyond its range</param>
    [Test]
    [Arguments(
        TimeSpan.TicksPerSecond,
        100 * TimeSpan.TicksPerSecond,
        96 * TimeSpan.TicksPerSecond,
        14 * TimeSpan.TicksPerSecond
    )]
    [Arguments(19L, 19L, 18L, 100_526_316L)]
    [Arguments(1L, long.MaxValue, long.MinValue, long.MaxValue)]
    public async Task Remaining_stays_defined_when_the_timestamp_moves_back(
        long frequency,
        long start,
        long now,
        long expectedTicks
    )
    {
        var clock = new ScriptedTimestampProvider(frequency, start);
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(10));
        clock.Timestamp = now;

        await Assert.That(deadline.Remaining(clock)).IsEqualTo(TimeSpan.FromTicks(expectedTicks));
    }

    /// <summary>Clock without a positive timestamp frequency rejected as TimeProvider.GetElapsedTime rejects it</summary>
    /// <param name="frequency">Invalid timestamps per second</param>
    [Test]
    [Arguments(0L)]
    [Arguments(-1L)]
    public async Task Remaining_rejects_a_clock_without_a_positive_frequency(long frequency)
    {
        var clock = new ScriptedTimestampProvider(frequency, 0);
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));

        await Assert.That(() => deadline.Remaining(clock)).Throws<InvalidOperationException>();
    }

    /// <summary>Overrun beyond the TimeSpan range held at the negation-safe minimum instead of overflowing</summary>
    /// <param name="budgetTicks">Budget at or near the most negative TimeSpan</param>
    /// <param name="elapsedTicks">Monotonic movement after construction</param>
    [Test]
    [Arguments(long.MinValue, 0L)]
    [Arguments(long.MinValue, 1L)]
    [Arguments(-long.MaxValue, 1L)]
    [Arguments(-long.MaxValue + 1, 2L)]
    public async Task Remaining_holds_an_unrepresentable_overrun_at_minus_MaxValue(
        long budgetTicks,
        long elapsedTicks
    )
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromTicks(budgetTicks));
        clock.Advance(TimeSpan.FromTicks(elapsedTicks));

        await Assert.That(deadline.Remaining(clock)).IsEqualTo(-TimeSpan.MaxValue);
    }

    /// <summary>Representable overrun next to the saturation bound kept exact</summary>
    [Test]
    public async Task Remaining_keeps_a_representable_overrun_next_to_the_bound_exact()
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromTicks(-long.MaxValue + 2));
        clock.Advance(TimeSpan.FromTicks(1));

        await Assert
            .That(deadline.Remaining(clock))
            .IsEqualTo(TimeSpan.FromTicks(-long.MaxValue + 1));
    }

    /// <summary>Remainder unaffected by wall clock corrections in either direction</summary>
    /// <param name="shiftSeconds">Wall clock correction relative to the origin</param>
    [Test]
    [Arguments(-86400L)]
    [Arguments(-5L)]
    [Arguments(5L)]
    [Arguments(86400L)]
    public async Task Remaining_ignores_wall_clock_jumps(long shiftSeconds)
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(10));
        clock.Advance(TimeSpan.FromSeconds(4));
        clock.SetUtcNow(ManualTimeProvider.Origin.AddSeconds(shiftSeconds));

        await Assert.That(deadline.Remaining(clock)).IsEqualTo(TimeSpan.FromSeconds(6));
    }

    /// <summary>Exhausted budget that a backward wall clock correction does not revive</summary>
    [Test]
    public async Task An_exactly_exhausted_deadline_stays_at_zero_when_the_wall_clock_moves_back()
    {
        var clock = new ManualTimeProvider();
        var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(3));
        clock.Advance(TimeSpan.FromSeconds(3));
        clock.SetUtcNow(ManualTimeProvider.Origin.AddHours(-1));

        await Assert.That(deadline.Remaining(clock)).IsEqualTo(TimeSpan.Zero);
    }
}
