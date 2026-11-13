using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Domain;

namespace EffectSystem.Tests;

/// <summary>Effect の不正状態に対する実行前防御</summary>
public sealed class EffectBackstop
{
    /// <summary>異なる要求型への unbox 時点での CLR 型拒否</summary>
    [Test]
    public async Task Cross_requirements_unbox_throws_before_effect_use()
    {
        var sideEffects = 0;
        var effect = new EffectContext<RequirementsOne, string>().Access(_ =>
            new EffectContext<NoRequirements, string>().Sync(() => ++sideEffects)
        );
        object boxed = effect;

        await Assert
            .That(() =>
            {
                _ = (Effect<RequirementsTwo, string, int>)boxed;
            })
            .ThrowsExactly<InvalidCastException>();
        await Assert.That(sideEffects).IsEqualTo(0);
    }

    /// <summary>同じ要求型への unbox 後の効果同一性</summary>
    [Test]
    public async Task Same_requirements_unbox_preserves_the_effect_value()
    {
        var sideEffects = 0;
        var effect = new EffectContext<RequirementsOne, string>().Access(_ =>
            new EffectContext<NoRequirements, string>().Sync(() => ++sideEffects)
        );
        object boxed = effect;

        var unboxed = (Effect<RequirementsOne, string, int>)boxed;
        var exit = await EffectTestExecution.Run(
            unboxed,
            new RequirementsOne(),
            CancellationToken.None
        );

        await Assert.That(unboxed.Equals(effect)).IsTrue();
        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 1 }).IsTrue();
        await Assert.That(sideEffects).IsEqualTo(1);
    }

    /// <summary>generic new 由来の未構築 Effect に対する副作用前拒否</summary>
    [Test]
    public async Task Generic_new_T_effect_throws_at_Effect_cs_guards_before_any_side_effect()
    {
#pragma warning disable EFFSYS008 // 未構築値を一次防御へ到達させる pinned test
        var effect = New<Effect<NoRequirements, string, int>>();
#pragma warning restore EFFSYS008

        await AssertUnconstructedEffectGuards(effect);
    }

    /// <summary>generic default 由来の未構築 Effect に対する副作用前拒否</summary>
    [Test]
    public async Task Generic_default_T_effect_throws_at_Effect_cs_guards_before_any_side_effect()
    {
#pragma warning disable EFFSYS008 // 未構築値を一次防御へ到達させる pinned test
        var effect = Default<Effect<NoRequirements, string, int>>();
#pragma warning restore EFFSYS008

        await AssertUnconstructedEffectGuards(effect);
    }

    /// <summary>未構築の Never 失敗 Effect に対する WidenFailure での副作用前拒否</summary>
    [Test]
    public async Task Generic_default_Never_failure_effect_throws_from_WidenFailure_before_any_side_effect()
    {
#pragma warning disable EFFSYS008 // 未構築値を一次防御へ到達させる pinned test
        var effect = Default<Effect<NoRequirements, Never, int>>();
#pragma warning restore EFFSYS008
        var sideEffects = 0;

        await Assert
            .That(() =>
                effect
                    .WidenFailure(new EffectContext<RequirementsOne, string>())
                    .Map(value => value + ++sideEffects)
            )
            .ThrowsExactly<UninitializedEffectException>();
        await Assert.That(sideEffects).IsEqualTo(0);
    }

    /// <summary>配列の既定要素の runtime 実行による専用欠陥</summary>
    [Test]
    public async Task Runtime_returns_the_uninitialized_defect_for_a_default_array_element()
    {
#pragma warning disable EFFSYS008 // 未構築値を runtime の一次防御へ到達させる pinned test
        var effects = new Effect<NoRequirements, string, int>[1];
#pragma warning restore EFFSYS008

        await AssertRuntimeReturnsUninitializedDefect(effects[0]);
    }

    /// <summary>未初期化 field の runtime 実行による専用欠陥</summary>
    [Test]
    public async Task Runtime_returns_the_uninitialized_defect_for_a_default_field()
    {
#pragma warning disable EFFSYS008 // 未構築値を runtime の一次防御へ到達させる pinned test
        var holder = new EffectHolder<Effect<NoRequirements, string, int>>();
#pragma warning restore EFFSYS008

        await AssertRuntimeReturnsUninitializedDefect(holder.Value);
    }

    private static T New<T>()
        where T : new() => new T();

    private static T Default<T>() => default!;

    private static async Task AssertRuntimeReturnsUninitializedDefect(
        Effect<NoRequirements, string, int> effect
    )
    {
        var exit = await EffectTestExecution.Run(
            effect,
            NoRequirements.Shared,
            CancellationToken.None
        );

        await Assert
            .That(
                exit is EffectExit<string, int>.Defected { Exception: UninitializedEffectException }
            )
            .IsTrue();
    }

    private static async Task AssertUnconstructedEffectGuards(
        Effect<NoRequirements, string, int> effect
    )
    {
        var fx = new EffectContext<NoRequirements, string>();
        var sideEffects = 0;

        await AssertUnconstructedExecutionGuards(effect);
        await Assert
            .That(() => effect.Map(value => value + ++sideEffects))
            .ThrowsExactly<UninitializedEffectException>();
        await Assert
            .That(() =>
                effect.Bind(value =>
                {
                    sideEffects++;
                    return fx.Succeed(value);
                })
            )
            .ThrowsExactly<UninitializedEffectException>();
        await Assert
            .That(() =>
                effect.MapFailure(failure =>
                {
                    sideEffects++;
                    return failure.Length;
                })
            )
            .ThrowsExactly<UninitializedEffectException>();
        await Assert
            .That(() =>
                effect.Recover(_ =>
                {
                    sideEffects++;
                    return fx.Succeed(0);
                })
            )
            .ThrowsExactly<UninitializedEffectException>();
        await Assert
            .That(() => effect.Provide(NoRequirements.Shared))
            .ThrowsExactly<UninitializedEffectException>();
        await Assert
            .That(() => effect.Select(value => value + ++sideEffects))
            .ThrowsExactly<UninitializedEffectException>();
        await Assert
            .That(() =>
                effect.SelectMany(
                    value =>
                    {
                        sideEffects++;
                        return fx.Succeed(value);
                    },
                    (first, second) => first + second
                )
            )
            .ThrowsExactly<UninitializedEffectException>();
        await Assert
            .That(() => effect.Zip(fx.Succeed(0)))
            .ThrowsExactly<UninitializedEffectException>();
        await Assert.That(sideEffects).IsEqualTo(0);
    }

    /// <summary>未構築 Effect の直接実行と runtime 経由の拒否</summary>
    /// <param name="effect">実行関数を持たない Effect</param>
    /// <returns>実行境界の診断の確認完了</returns>
    private static async Task AssertUnconstructedExecutionGuards(
        Effect<NoRequirements, string, int> effect
    )
    {
        await AssertRuntimeReturnsUninitializedDefect(effect);
        await Assert
            .That(async () =>
                await effect.Run(
                    NoRequirements.Shared,
                    EffectTestExecution.Deadline,
                    CancellationToken.None
                )
            )
            .ThrowsExactly<UninitializedEffectException>();
    }

    private sealed class RequirementsOne : IEffectRequirements;

    private sealed class RequirementsTwo : IEffectRequirements;

    private sealed class EffectHolder<T>
    {
        internal T Value = default!;
    }
}
