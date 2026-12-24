using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>例外を持つ終了の等値の契約</summary>
public sealed class ExceptionEqualityContract
{
    /// <summary>同じ例外を持つ欠陥だけの等値</summary>
    [Test]
    public async Task Defected_exits_are_equal_only_when_they_hold_the_same_exception()
    {
        var exception = new InvalidOperationException("bug");
        EffectExit<string, int> exit = new EffectExit<string, int>.Defected(exception);
        EffectExit<string, int> same = new EffectExit<string, int>.Defected(exception);
        EffectExit<string, int> other = new EffectExit<string, int>.Defected(
            new InvalidOperationException("bug")
        );

        await Assert.That(exit == same).IsTrue();
        await Assert.That(exit.GetHashCode()).IsEqualTo(same.GetHashCode());
        await Assert.That(exit == other).IsFalse();
        await Assert.That(exit.Equals(null)).IsFalse();
        await Assert.That(exit == new EffectExit<string, int>.Canceled()).IsFalse();
    }

    /// <summary>値として返された取り消しどうしの等値</summary>
    [Test]
    public async Task Canceled_exits_returned_as_values_are_equal()
    {
        var exit = new EffectExit<string, int>.Canceled();
        var same = new EffectExit<string, int>.Canceled();

        await Assert.That(exit == same).IsTrue();
        await Assert.That(exit.GetHashCode()).IsEqualTo(same.GetHashCode());
        await Assert.That(exit.Equals(null)).IsFalse();
    }

    /// <summary>同じ例外を持つ使用の送出だけの等値</summary>
    [Test]
    public async Task Thrown_use_outcomes_are_equal_only_when_they_hold_the_same_exception()
    {
        var exception = new InvalidOperationException("bug");
        ResourceUseOutcome<string, int> outcome = new ResourceUseOutcome<string, int>.Threw(
            exception
        );
        ResourceUseOutcome<string, int> same = new ResourceUseOutcome<string, int>.Threw(exception);
        ResourceUseOutcome<string, int> other = new ResourceUseOutcome<string, int>.Threw(
            new InvalidOperationException("bug")
        );

        await Assert.That(outcome == same).IsTrue();
        await Assert.That(outcome.GetHashCode()).IsEqualTo(same.GetHashCode());
        await Assert.That(outcome == other).IsFalse();
        await Assert.That(outcome.Equals(null)).IsFalse();
    }
}
