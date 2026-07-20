namespace EffectSystem.Domain;

/// <summary>成功値を写す combinator</summary>
public static class EffectMapping
{
    /// <summary>成功値だけを写す純粋な変換</summary>
    /// <typeparam name="TRequirements">環境から読む要求能力</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">変換前の成功値の型</typeparam>
    /// <typeparam name="TResult">変換後の成功値の型</typeparam>
    /// <param name="effect">変換の対象になる効果の記述</param>
    /// <param name="selector">成功値を変換する純粋な関数</param>
    /// <returns>成功値を変換した効果の記述</returns>
    /// <exception cref="InvalidOperationException">生成関数で構築されていない効果を操作した場合</exception>
    public static Effect<TRequirements, TFailure, TResult> Map<TRequirements, TFailure, TValue, TResult>(
        this Effect<TRequirements, TFailure, TValue> effect, Func<TValue, TResult> selector)
        where TRequirements : IEffectRequirements
    {
        var run = effect.RequireRun();
        return new Effect<TRequirements, TFailure, TResult>(async (requirements, cancellationToken) =>
        {
            var exit = await run(requirements, cancellationToken).ConfigureAwait(false);
            return exit switch
            {
                EffectExit<TFailure, TValue>.Succeeded succeeded =>
                    new EffectExit<TFailure, TResult>.Succeeded(selector(succeeded.Value)),
                EffectExit<TFailure, TValue>.Failed failed =>
                    new EffectExit<TFailure, TResult>.Failed(failed.Failure),
                EffectExit<TFailure, TValue>.Defected defected =>
                    new EffectExit<TFailure, TResult>.Defected(defected.Exception),
                EffectExit<TFailure, TValue>.Canceled =>
                    new EffectExit<TFailure, TResult>.Canceled(),
            };
        });
    }

    /// <summary><see cref="Map{TRequirements, TFailure, TValue, TResult}"/> に等しい query 式の射影</summary>
    /// <typeparam name="TRequirements">環境から読む要求能力</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">変換前の成功値の型</typeparam>
    /// <typeparam name="TResult">変換後の成功値の型</typeparam>
    /// <param name="effect">変換の対象になる効果の記述</param>
    /// <param name="selector">成功値を変換する純粋な関数</param>
    /// <returns>成功値を変換した効果の記述</returns>
    public static Effect<TRequirements, TFailure, TResult> Select<TRequirements, TFailure, TValue, TResult>(
        this Effect<TRequirements, TFailure, TValue> effect, Func<TValue, TResult> selector)
        where TRequirements : IEffectRequirements =>
        effect.Map(selector);
}
