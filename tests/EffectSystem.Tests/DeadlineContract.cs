using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>Absolute deadline construction and signed remaining duration</summary>
public sealed class DeadlineContract
{
    /// <summary>Budget addition at the supplied clock instant</summary>
    /// <param name="ticks">Positive or expired budget in ticks</param>
    [Test]
    [Arguments(-1L)]
    [Arguments(0L)]
    [Arguments(1L)]
    [Arguments(86400000000000L)]
    public async Task FromBudget_adds_the_budget_without_clamping(long ticks)
    {
        var clock = new ManualTimeProvider();
        var budget = TimeSpan.FromTicks(ticks);
        var deadline = Deadline.FromBudget(clock, budget);

        await Assert.That(deadline.At).IsEqualTo(ManualTimeProvider.Origin + budget);
        await Assert.That(deadline.Remaining(clock)).IsEqualTo(budget);
    }

    /// <summary>Signed remainder after forward and backward clock movement</summary>
    [Test]
    public async Task Remaining_uses_the_current_clock_without_mutating_the_deadline()
    {
        var clock = new ManualTimeProvider();
        var deadline = new Deadline(ManualTimeProvider.Origin.AddSeconds(10));
        clock.Advance(TimeSpan.FromSeconds(4));
        await Assert.That(deadline.Remaining(clock)).IsEqualTo(TimeSpan.FromSeconds(6));
        clock.Advance(TimeSpan.FromSeconds(6));
        await Assert.That(deadline.Remaining(clock)).IsEqualTo(TimeSpan.Zero);
        clock.Advance(TimeSpan.FromTicks(1));
        await Assert.That(deadline.Remaining(clock)).IsEqualTo(TimeSpan.FromTicks(-1));
        clock.SetUtcNow(ManualTimeProvider.Origin.AddSeconds(-5));
        await Assert.That(deadline.Remaining(clock)).IsEqualTo(TimeSpan.FromSeconds(15));
        await Assert.That(deadline.At).IsEqualTo(ManualTimeProvider.Origin.AddSeconds(10));
    }
}
