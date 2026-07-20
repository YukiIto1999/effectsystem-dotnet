namespace EffectSystem.Domain;

/// <summary>非成功終了の伝播</summary>
internal static class EffectExitPropagation
{
    /// <summary>非成功終了を成功値型だけ変えて移す伝播</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TSource">変換前の成功値の型</typeparam>
    /// <typeparam name="TTarget">変換後の成功値の型</typeparam>
    /// <param name="exit">非成功終了を前提として Succeeded を fallback 扱いする入力</param>
    /// <param name="succeededMessage">Succeeded 入力を Defected へ変える例外のメッセージ</param>
    /// <returns>非成功終了の伝播結果で Succeeded 入力時だけ succeededMessage を持つ Defected</returns>
    internal static EffectExit<TFailure, TTarget> PropagateNonSuccess<TFailure, TSource, TTarget>(
        EffectExit<TFailure, TSource> exit,
        string succeededMessage) =>
        exit switch
        {
            EffectExit<TFailure, TSource>.Failed failed =>
                new EffectExit<TFailure, TTarget>.Failed(failed.Failure),
            EffectExit<TFailure, TSource>.Defected defected =>
                new EffectExit<TFailure, TTarget>.Defected(defected.Exception),
            EffectExit<TFailure, TSource>.Canceled =>
                new EffectExit<TFailure, TTarget>.Canceled(),
            EffectExit<TFailure, TSource>.Succeeded =>
                new EffectExit<TFailure, TTarget>.Defected(
                    new InvalidOperationException(succeededMessage)),
        };
}
