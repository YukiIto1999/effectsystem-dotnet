using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>複数効果を逐次合成する代数 combinator 契約</summary>
public sealed class EffectAlgebra
{
    private static ValueTask<EffectExit<TFailure, TValue>> Run<TFailure, TValue>(
        Effect<NoRequirements, TFailure, TValue> effect
    ) => EffectTestExecution.Run(effect, NoRequirements.Shared, CancellationToken.None);

    /// <summary>成功値の入力順ペアへの結合</summary>
    [Test]
    public async Task Zip_combines_the_success_values_of_two_effects_into_a_pair()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var effect = fx.Succeed(2).Zip(fx.Succeed("x"));

        var exit = await Run(effect);

        await Assert
            .That(
                exit is EffectExit<string, (int First, string Second)>.Succeeded { Value: (2, "x") }
            )
            .IsTrue();
    }

    /// <summary>先頭効果の失敗終了の保持</summary>
    [Test]
    public async Task Zip_short_circuits_on_the_first_failure()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var effect = fx.Fail<int>("boom").Zip(fx.Succeed("x"));

        var exit = await Run(effect);

        await Assert
            .That(exit is EffectExit<string, (int First, string Second)>.Failed { Failure: "boom" })
            .IsTrue();
    }

    /// <summary>走査順を保つ成功値の収集</summary>
    [Test]
    public async Task Traverse_collects_the_success_values_in_order()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var effect = fx.Traverse([1, 2, 3], value => fx.Succeed(value * 10));

        var exit = await Run(effect);

        await Assert
            .That(exit is EffectExit<string, IReadOnlyList<int>>.Succeeded { Value: [10, 20, 30] })
            .IsTrue();
    }

    /// <summary>最初の失敗要素での走査停止</summary>
    [Test]
    public async Task Traverse_short_circuits_on_the_first_failing_element()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var reached = 0;
        var effect = fx.Traverse(
            [1, 2, 3],
            value =>
            {
                reached = value;
                return value == 2 ? fx.Fail<int>("stop") : fx.Succeed(value);
            }
        );

        var exit = await Run(effect);

        await Assert
            .That(exit is EffectExit<string, IReadOnlyList<int>>.Failed { Failure: "stop" })
            .IsTrue();
        await Assert.That(reached).IsEqualTo(2);
    }
}
