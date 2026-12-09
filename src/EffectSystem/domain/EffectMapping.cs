namespace EffectSystem.Domain;

/// <summary><c>Effect</c> の成功値を変換する拡張メソッド</summary>
public static class EffectMapping
{
    /// <summary>成功値だけの別の型への変換</summary>
    /// <typeparam name="TRequirements">実行に必要な依存関係を提供する型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">変換前の成功値の型</typeparam>
    /// <typeparam name="TResult">変換後の成功値の型</typeparam>
    /// <param name="effect">成功値を変換する <c>Effect</c></param>
    /// <param name="selector">成功値を変換する関数。失敗、例外、キャンセルの場合は呼び出しなし</param>
    /// <returns>依存関係と失敗の型を保ち、成功値の型だけを変更した <c>Effect</c></returns>
    /// <exception cref="UninitializedEffectException"><paramref name="effect"/> に実行関数が設定されていない場合</exception>
    public static Effect<TRequirements, TFailure, TResult> Map<
        TRequirements,
        TFailure,
        TValue,
        TResult
    >(this Effect<TRequirements, TFailure, TValue> effect, Func<TValue, TResult> selector)
        where TRequirements : IEffectRequirements
    {
        var run = effect.RequireRun();
        return new Effect<TRequirements, TFailure, TResult>(
            async (requirements, deadline, cancellationToken) =>
            {
                var exit = await run(requirements, deadline, cancellationToken)
                    .ConfigureAwait(false);
                return exit switch
                {
                    EffectExit<TFailure, TValue>.Succeeded succeeded => new EffectExit<
                        TFailure,
                        TResult
                    >.Succeeded(selector(succeeded.Value)),
                    EffectExit<TFailure, TValue>.Failed failed => new EffectExit<
                        TFailure,
                        TResult
                    >.Failed(failed.Failure),
                    EffectExit<TFailure, TValue>.Defected defected => new EffectExit<
                        TFailure,
                        TResult
                    >.Defected(defected.Exception),
                    EffectExit<TFailure, TValue>.Canceled canceled => new EffectExit<
                        TFailure,
                        TResult
                    >.Canceled
                    {
                        Thrown = canceled.Thrown,
                    },
                };
            }
        );
    }

    /// <summary>LINQ クエリ式から <see cref="Map{TRequirements, TFailure, TValue, TResult}"/> を使うための射影</summary>
    /// <typeparam name="TRequirements">実行に必要な依存関係を提供する型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">変換前の成功値の型</typeparam>
    /// <typeparam name="TResult">変換後の成功値の型</typeparam>
    /// <param name="effect">成功値を変換する <c>Effect</c></param>
    /// <param name="selector">成功値を変換する関数</param>
    /// <returns><see cref="Map{TRequirements, TFailure, TValue, TResult}"/> と同じ結果を返す <c>Effect</c></returns>
    public static Effect<TRequirements, TFailure, TResult> Select<
        TRequirements,
        TFailure,
        TValue,
        TResult
    >(this Effect<TRequirements, TFailure, TValue> effect, Func<TValue, TResult> selector)
        where TRequirements : IEffectRequirements => effect.Map(selector);
}
