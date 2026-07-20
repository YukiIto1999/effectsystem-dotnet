namespace EffectSystem.Domain;

/// <summary>効果を逐次に連ねる combinator</summary>
public static class EffectSequencing
{
    /// <summary>成功のときだけ次の効果へ進む連結</summary>
    /// <typeparam name="TRequirements">環境から読む要求能力</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TResult">次の効果が返す成功値の型</typeparam>
    /// <param name="effect">前段になる効果の記述</param>
    /// <param name="bind">成功値から次の効果を作る関数</param>
    /// <returns>前段の成功に依存して次段を実行する効果の記述</returns>
    /// <exception cref="InvalidOperationException">生成関数で構築されていない効果を操作した場合</exception>
    public static Effect<TRequirements, TFailure, TResult> Bind<TRequirements, TFailure, TValue, TResult>(
        this Effect<TRequirements, TFailure, TValue> effect,
        Func<TValue, Effect<TRequirements, TFailure, TResult>> bind)
        where TRequirements : IEffectRequirements
    {
        var run = effect.RequireRun();
        return new Effect<TRequirements, TFailure, TResult>(async (requirements, cancellationToken) =>
        {
            var exit = await run(requirements, cancellationToken).ConfigureAwait(false);
            return exit is EffectExit<TFailure, TValue>.Succeeded succeeded
                ? await bind(succeeded.Value).Run(requirements, cancellationToken).ConfigureAwait(false)
                : EffectExitPropagation.PropagateNonSuccess<TFailure, TValue, TResult>(
                    exit,
                    "成功は失敗の伝播の対象でない。");
        });
    }

    /// <summary><see cref="Bind{TRequirements, TFailure, TValue, TResult}"/> と写像から導く query 式の連結</summary>
    /// <typeparam name="TRequirements">環境から読む要求能力</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TIntermediate">中間の効果が返す値の型</typeparam>
    /// <typeparam name="TResult">最終の成功値の型</typeparam>
    /// <param name="effect">前段になる効果の記述</param>
    /// <param name="bind">成功値から中間の効果を作る関数</param>
    /// <param name="project">元の値と中間の値から最終の値を作る関数</param>
    /// <returns>中間の効果を連ねて最終の値を作る効果の記述</returns>
    public static Effect<TRequirements, TFailure, TResult> SelectMany<TRequirements, TFailure, TValue, TIntermediate, TResult>(
        this Effect<TRequirements, TFailure, TValue> effect,
        Func<TValue, Effect<TRequirements, TFailure, TIntermediate>> bind,
        Func<TValue, TIntermediate, TResult> project)
        where TRequirements : IEffectRequirements =>
        effect.Bind(value => bind(value).Map(intermediate => project(value, intermediate)));

    /// <summary>逐次に実行した二つの成功値の組への結合</summary>
    /// <typeparam name="TRequirements">環境から読む要求能力</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">先に実行する効果の成功値の型</typeparam>
    /// <typeparam name="TOther">もう一方の効果の成功値の型</typeparam>
    /// <param name="effect">先に実行する効果の記述</param>
    /// <param name="other">この効果の成功の後に実行するもう一方の効果</param>
    /// <returns>両方の成功値を組にした効果の記述</returns>
    public static Effect<TRequirements, TFailure, (TValue First, TOther Second)> Zip<TRequirements, TFailure, TValue, TOther>(
        this Effect<TRequirements, TFailure, TValue> effect,
        Effect<TRequirements, TFailure, TOther> other)
        where TRequirements : IEffectRequirements =>
        effect.Bind(first => other.Map(second => (first, second)));
}
