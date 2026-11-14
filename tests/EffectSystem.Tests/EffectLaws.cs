using CsCheck;
using EffectSystem.Domain;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>効果代数則の property-based 検査</summary>
/// <remarks>同じ要求の下で二つの記述を実行した終了の一致による則の成立の判定</remarks>
public sealed class EffectLaws
{
    private static async ValueTask<EffectExit<string, int>> RunAsync(
        Effect<NoRequirements, string, int> effect
    )
    {
        var execution = EffectTestExecution.Run(
            effect,
            NoRequirements.Shared,
            CancellationToken.None
        );
        // 法則検証は同期完了する効果だけを対象とする
        if (!execution.IsCompleted)
            throw new InvalidOperationException("法則検証では未完了の効果を実行できません。");

        return await execution;
    }

    private static async Task<bool> SameExitAsync(
        Effect<NoRequirements, string, int> left,
        Effect<NoRequirements, string, int> right
    ) => await RunAsync(left) == await RunAsync(right);

    private static Effect<NoRequirements, string, int> Succeed(int value) =>
        new EffectContext<NoRequirements, string>().Succeed(value);

    private static Effect<NoRequirements, string, int> Fail(string failure) =>
        new EffectContext<NoRequirements, string>().Fail<int>(failure);

    private static Effect<NoRequirements, string, int> Continue(int value) =>
        value % 2 == 0 ? Succeed(value + 1) : Fail("odd");

    private static Effect<NoRequirements, string, int> Branch(int value) =>
        value > 100 ? Fail("large") : Succeed(value * 2);

    /// <summary>Map における恒等写像との同値性</summary>
    [Test]
    public async Task Map_satisfies_the_functor_identity_law()
    {
        await Gen.Int.SampleAsync(async value =>
            await SameExitAsync(Succeed(value).Map(item => item), Succeed(value))
            && await SameExitAsync(Fail("e").Map(item => item), Fail("e"))
        );
    }

    /// <summary>Map の逐次適用と合成写像適用の同値性</summary>
    [Test]
    public async Task Map_satisfies_the_functor_composition_law()
    {
        await Gen.Int.SampleAsync(async value =>
        {
            int F(int item) => item + 7;
            int G(int item) => item * 3;
            return await SameExitAsync(
                    Succeed(value).Map(F).Map(G),
                    Succeed(value).Map(item => G(F(item)))
                )
                && await SameExitAsync(Fail("e").Map(F).Map(G), Fail("e").Map(item => G(F(item))));
        });
    }

    /// <summary>Succeed 後の Bind と直接適用の同値性</summary>
    [Test]
    public async Task Bind_satisfies_the_monad_left_identity_law()
    {
        await Gen.Int.SampleAsync(async value =>
            await SameExitAsync(Succeed(value).Bind(Continue), Continue(value))
        );
    }

    /// <summary>Succeed への Bind と元の効果の同値性</summary>
    [Test]
    public async Task Bind_satisfies_the_monad_right_identity_law()
    {
        await Gen.Int.SampleAsync(async value =>
            await SameExitAsync(Succeed(value).Bind(Succeed), Succeed(value))
            && await SameExitAsync(Fail("e").Bind(Succeed), Fail("e"))
        );
    }

    /// <summary>Bind の結合順に依存しない終了状態</summary>
    [Test]
    public async Task Bind_satisfies_the_monad_associativity_law()
    {
        await Gen.Int.SampleAsync(async value =>
            await SameExitAsync(
                Succeed(value).Bind(Continue).Bind(Branch),
                Succeed(value).Bind(item => Continue(item).Bind(Branch))
            )
            && await SameExitAsync(
                Fail("e").Bind(Continue).Bind(Branch),
                Fail("e").Bind(item => Continue(item).Bind(Branch))
            )
        );
    }
}
