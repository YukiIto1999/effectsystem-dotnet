namespace EffectSystem.Domain;

/// <summary>時間の上限を課す combinator</summary>
public static class EffectTimeout
{
    /// <summary>時間の上限の超過を想定内の失敗へ写す打ち切り</summary>
    /// <remarks>上限に由来する取り消しだけを失敗へ写す弁別</remarks>
    /// <typeparam name="TRequirements">環境から読む要求能力</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">成功の値の型</typeparam>
    /// <param name="effect">上限を課す対象になる効果の記述</param>
    /// <param name="duration">成功を待つ時間の上限</param>
    /// <param name="onTimeout">上限を超えたときの想定内の失敗を作る関数</param>
    /// <returns>上限内で終わるか上限の超過を想定内の失敗で終える効果の記述</returns>
    /// <exception cref="InvalidOperationException">生成関数で構築されていない効果を操作した場合</exception>
    public static Effect<TRequirements, TFailure, TValue> Timeout<TRequirements, TFailure, TValue>(
        this Effect<TRequirements, TFailure, TValue> effect, TimeSpan duration, Func<TFailure> onTimeout)
        where TRequirements : IEffectRequirements
    {
        var run = effect.RequireRun();
        return new Effect<TRequirements, TFailure, TValue>(async (requirements, cancellationToken) =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(duration);
            var exit = await run(requirements, timeout.Token).ConfigureAwait(false);
            return exit is EffectExit<TFailure, TValue>.Canceled
                   && timeout.IsCancellationRequested
                   && !cancellationToken.IsCancellationRequested
                ? new EffectExit<TFailure, TValue>.Failed(onTimeout())
                : exit;
        });
    }
}
