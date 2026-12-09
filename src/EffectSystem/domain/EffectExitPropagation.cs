namespace EffectSystem.Domain;

/// <summary>成功以外の実行結果の別の成功値型への引き継ぎ</summary>
internal static class EffectExitPropagation
{
    /// <summary>失敗、例外、キャンセルを保ったままの、成功値の型の変更</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TSource">変換前の成功値の型</typeparam>
    /// <typeparam name="TTarget">変換後の成功値の型</typeparam>
    /// <param name="exit">引き継ぐ実行結果。成功は呼び出し側の誤り扱い</param>
    /// <param name="succeededMessage">成功が渡された場合に作る例外のメッセージ</param>
    /// <returns>成功値の型を変更した実行結果。成功が渡された場合は <see cref="InvalidOperationException"/> を含む結果</returns>
    internal static EffectExit<TFailure, TTarget> PropagateNonSuccess<TFailure, TSource, TTarget>(
        EffectExit<TFailure, TSource> exit,
        string succeededMessage
    ) =>
        exit switch
        {
            EffectExit<TFailure, TSource>.Failed failed => new EffectExit<TFailure, TTarget>.Failed(
                failed.Failure
            ),
            EffectExit<TFailure, TSource>.Defected defected => new EffectExit<
                TFailure,
                TTarget
            >.Defected(defected.Exception),
            EffectExit<TFailure, TSource>.Canceled canceled => new EffectExit<
                TFailure,
                TTarget
            >.Canceled
            {
                Thrown = canceled.Thrown,
            },
            EffectExit<TFailure, TSource>.Succeeded => new EffectExit<TFailure, TTarget>.Defected(
                new InvalidOperationException(succeededMessage)
            ),
        };
}
