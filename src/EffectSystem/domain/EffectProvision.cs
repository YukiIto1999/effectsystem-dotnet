namespace EffectSystem.Domain;

/// <summary><c>Effect</c> に実行時の依存関係を設定する拡張メソッド</summary>
public static class EffectProvision
{
    /// <summary>必要な依存関係を設定し、追加の依存関係を要求しない <c>Effect</c> の返却</summary>
    /// <typeparam name="TRequirements">実行に必要な依存関係を提供する型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">成功の値の型</typeparam>
    /// <param name="effect">依存関係を設定する <c>Effect</c></param>
    /// <param name="requirements">実行時に <paramref name="effect"/> へ渡す依存関係</param>
    /// <returns>実行時に指定された依存関係を使う <see cref="NoRequirements"/> の <c>Effect</c></returns>
    /// <exception cref="UninitializedEffectException"><paramref name="effect"/> に実行関数が設定されていない場合</exception>
    public static Effect<NoRequirements, TFailure, TValue> Provide<TRequirements, TFailure, TValue>(
        this Effect<TRequirements, TFailure, TValue> effect,
        TRequirements requirements
    )
        where TRequirements : IEffectRequirements
    {
        var run = effect.RequireRun();
        return new Effect<NoRequirements, TFailure, TValue>(
            (_, deadline, cancellationToken) => run(requirements, deadline, cancellationToken)
        );
    }
}
