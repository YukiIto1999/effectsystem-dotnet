namespace EffectSystem.Domain;

/// <summary>要求を充足する combinator</summary>
public static class EffectProvision
{
    /// <summary>要求の付与による <see cref="NoRequirements"/> への畳み込み</summary>
    /// <typeparam name="TRequirements">環境から読む要求能力</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">成功の値の型</typeparam>
    /// <param name="effect">要求を畳む対象になる効果の記述</param>
    /// <param name="requirements">この効果に与える要求能力の実装</param>
    /// <returns>要求を畳んだ効果の記述</returns>
    /// <exception cref="InvalidOperationException">生成関数で構築されていない効果を操作した場合</exception>
    public static Effect<NoRequirements, TFailure, TValue> Provide<TRequirements, TFailure, TValue>(
        this Effect<TRequirements, TFailure, TValue> effect, TRequirements requirements)
        where TRequirements : IEffectRequirements
    {
        var run = effect.RequireRun();
        return new Effect<NoRequirements, TFailure, TValue>((_, cancellationToken) => run(requirements, cancellationToken));
    }
}
