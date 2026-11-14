namespace EffectSystem.Domain;

/// <summary>複数の <c>Effect</c> を順番に実行するための拡張メソッド</summary>
public static class EffectSequencing
{
    /// <summary>最初の処理が成功した場合だけの次の <c>Effect</c> の実行</summary>
    /// <typeparam name="TRequirements">実行に必要な依存関係を提供する型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TResult">次の効果が返す成功値の型</typeparam>
    /// <param name="effect">最初に実行する <c>Effect</c></param>
    /// <param name="bind">最初の成功値から次に実行する <c>Effect</c> を作る関数</param>
    /// <returns>最初の処理が失敗、例外、キャンセルで終了した場合は、その結果を引き継ぐ <c>Effect</c></returns>
    /// <exception cref="UninitializedEffectException"><paramref name="effect"/> に実行関数が設定されていない場合</exception>
    public static Effect<TRequirements, TFailure, TResult> Bind<
        TRequirements,
        TFailure,
        TValue,
        TResult
    >(
        this Effect<TRequirements, TFailure, TValue> effect,
        Func<TValue, Effect<TRequirements, TFailure, TResult>> bind
    )
        where TRequirements : IEffectRequirements
    {
        var run = effect.RequireRun();
        return new Effect<TRequirements, TFailure, TResult>(
            async (requirements, deadline, cancellationToken) =>
            {
                var exit = await run(requirements, deadline, cancellationToken)
                    .ConfigureAwait(false);
                return exit is EffectExit<TFailure, TValue>.Succeeded succeeded
                    ? await bind(succeeded.Value)
                        .Run(requirements, deadline, cancellationToken)
                        .ConfigureAwait(false)
                    : EffectExitPropagation.PropagateNonSuccess<TFailure, TValue, TResult>(
                        exit,
                        "成功は失敗の伝播の対象でない。"
                    );
            }
        );
    }

    /// <summary>LINQ クエリ式から <see cref="Bind{TRequirements, TFailure, TValue, TResult}"/> を使うための連結</summary>
    /// <typeparam name="TRequirements">実行に必要な依存関係を提供する型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TIntermediate">中間の効果が返す値の型</typeparam>
    /// <typeparam name="TResult">最終の成功値の型</typeparam>
    /// <param name="effect">最初に実行する <c>Effect</c></param>
    /// <param name="bind">最初の成功値から次に実行する <c>Effect</c> を作る関数</param>
    /// <param name="project">元の値と中間の値から最終の値を作る関数</param>
    /// <returns>2 つの処理を順番に実行し、両方の成功値から最終値を作る <c>Effect</c></returns>
    public static Effect<TRequirements, TFailure, TResult> SelectMany<
        TRequirements,
        TFailure,
        TValue,
        TIntermediate,
        TResult
    >(
        this Effect<TRequirements, TFailure, TValue> effect,
        Func<TValue, Effect<TRequirements, TFailure, TIntermediate>> bind,
        Func<TValue, TIntermediate, TResult> project
    )
        where TRequirements : IEffectRequirements =>
        effect.Bind(value => bind(value).Map(intermediate => project(value, intermediate)));

    /// <summary>2 つの <c>Effect</c> を順番に実行し、両方の成功値の組への集約</summary>
    /// <typeparam name="TRequirements">実行に必要な依存関係を提供する型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">先に実行する効果の成功値の型</typeparam>
    /// <typeparam name="TOther">もう一方の効果の成功値の型</typeparam>
    /// <param name="effect">先に実行する <c>Effect</c></param>
    /// <param name="other"><paramref name="effect"/> が成功した後に実行する <c>Effect</c></param>
    /// <returns>両方が成功した場合に、成功値を実行順の組で返す <c>Effect</c></returns>
    public static Effect<TRequirements, TFailure, (TValue First, TOther Second)> Zip<
        TRequirements,
        TFailure,
        TValue,
        TOther
    >(
        this Effect<TRequirements, TFailure, TValue> effect,
        Effect<TRequirements, TFailure, TOther> other
    )
        where TRequirements : IEffectRequirements =>
        effect.Bind(first => other.Map(second => (first, second)));
}
