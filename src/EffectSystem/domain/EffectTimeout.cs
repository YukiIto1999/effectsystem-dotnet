namespace EffectSystem.Domain;

/// <summary><c>Effect</c> にタイムアウトを設定する拡張メソッド</summary>
public static class EffectTimeout
{
    /// <summary>指定時間の経過後に <c>CancellationToken</c> でキャンセルを通知し、タイムアウトによるキャンセルを想定内の失敗へ変換する</summary>
    /// <remarks>
    /// 処理が <c>CancellationToken</c> に応答するまで完了を待つため、指定時間に処理を強制停止するものではない。
    /// <c>Canceled</c>が返された時点で時間制限用トークンだけがキャンセル要求済みの場合に、タイムアウトとして扱う。
    /// 呼び出し元のトークンもキャンセル要求済みの場合は<c>Canceled</c>のまま返す。
    /// </remarks>
    /// <typeparam name="TRequirements">実行に必要な依存関係を提供する型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">成功の値の型</typeparam>
    /// <param name="effect">タイムアウトを設定する <c>Effect</c></param>
    /// <param name="duration">キャンセルを通知するまでの時間</param>
    /// <param name="onTimeout">タイムアウト時に返す想定内の失敗を作る関数</param>
    /// <returns>タイムアウトによるキャンセルだけを想定内の失敗へ変換する <c>Effect</c></returns>
    /// <exception cref="InvalidOperationException"><paramref name="effect"/> に実行関数が設定されていない場合</exception>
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
