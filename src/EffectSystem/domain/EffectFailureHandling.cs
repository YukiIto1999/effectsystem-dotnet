namespace EffectSystem.Domain;

/// <summary>想定内の失敗を扱う combinator</summary>
public static class EffectFailureHandling
{
    /// <summary>想定内の失敗だけを写す型の変換</summary>
    /// <typeparam name="TRequirements">環境から読む要求能力</typeparam>
    /// <typeparam name="TFailure">写像前の失敗の型</typeparam>
    /// <typeparam name="TFailureMapped">写像後の失敗の型</typeparam>
    /// <typeparam name="TValue">成功の値の型</typeparam>
    /// <param name="effect">写像の対象になる効果の記述</param>
    /// <param name="selector">想定内の失敗を変換する関数</param>
    /// <returns>失敗の型を写した効果の記述</returns>
    /// <exception cref="InvalidOperationException">生成関数で構築されていない効果を操作した場合</exception>
    public static Effect<TRequirements, TFailureMapped, TValue> MapFailure<TRequirements, TFailure, TFailureMapped, TValue>(
        this Effect<TRequirements, TFailure, TValue> effect, Func<TFailure, TFailureMapped> selector)
        where TRequirements : IEffectRequirements
    {
        var run = effect.RequireRun();
        return new Effect<TRequirements, TFailureMapped, TValue>(async (requirements, cancellationToken) =>
        {
            var exit = await run(requirements, cancellationToken).ConfigureAwait(false);
            return exit switch
            {
                EffectExit<TFailure, TValue>.Succeeded succeeded =>
                    new EffectExit<TFailureMapped, TValue>.Succeeded(succeeded.Value),
                EffectExit<TFailure, TValue>.Failed failed =>
                    new EffectExit<TFailureMapped, TValue>.Failed(selector(failed.Failure)),
                EffectExit<TFailure, TValue>.Defected defected =>
                    new EffectExit<TFailureMapped, TValue>.Defected(defected.Exception),
                EffectExit<TFailure, TValue>.Canceled =>
                    new EffectExit<TFailureMapped, TValue>.Canceled(),
            };
        });
    }

    /// <summary>想定内の失敗だけからの回復</summary>
    /// <typeparam name="TRequirements">環境から読む要求能力</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">成功の値の型</typeparam>
    /// <param name="effect">回復の対象になる効果の記述</param>
    /// <param name="handler">想定内の失敗から回復の効果を作る関数</param>
    /// <returns>想定内の失敗を回復しうる効果の記述</returns>
    /// <exception cref="InvalidOperationException">生成関数で構築されていない効果を操作した場合</exception>
    public static Effect<TRequirements, TFailure, TValue> Recover<TRequirements, TFailure, TValue>(
        this Effect<TRequirements, TFailure, TValue> effect,
        Func<TFailure, Effect<TRequirements, TFailure, TValue>> handler)
        where TRequirements : IEffectRequirements
    {
        var run = effect.RequireRun();
        return new Effect<TRequirements, TFailure, TValue>(async (requirements, cancellationToken) =>
        {
            var exit = await run(requirements, cancellationToken).ConfigureAwait(false);
            return exit is EffectExit<TFailure, TValue>.Failed failed
                ? await handler(failed.Failure).Run(requirements, cancellationToken).ConfigureAwait(false)
                : exit;
        });
    }
}
