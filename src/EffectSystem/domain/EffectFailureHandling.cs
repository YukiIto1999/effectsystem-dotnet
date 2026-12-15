using TypeModeling.Domain;

namespace EffectSystem.Domain;

/// <summary><c>Effect</c> の想定内の失敗を変換または処理する拡張メソッド</summary>
public static class EffectFailureHandling
{
    private const string FailedNeverMessage = "Never を失敗型に持つ Effect が Failed で終了した。";

    /// <summary>想定内の失敗だけの別の型への変換</summary>
    /// <typeparam name="TRequirements">実行に必要な依存関係を提供する型</typeparam>
    /// <typeparam name="TFailure">変換前の失敗の型</typeparam>
    /// <typeparam name="TFailureMapped">変換後の失敗の型</typeparam>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <param name="effect">失敗を変換する <c>Effect</c></param>
    /// <param name="selector">想定内の失敗を変換する関数。成功、例外、キャンセルの場合は呼び出しなし</param>
    /// <returns>依存関係と成功値の型を保ち、失敗の型だけを変更した <c>Effect</c></returns>
    /// <exception cref="UninitializedEffectException"><paramref name="effect"/> に実行関数が設定されていない場合</exception>
    public static Effect<TRequirements, TFailureMapped, TValue> MapFailure<
        TRequirements,
        TFailure,
        TFailureMapped,
        TValue
    >(this Effect<TRequirements, TFailure, TValue> effect, Func<TFailure, TFailureMapped> selector)
        where TRequirements : IEffectRequirements
    {
        var run = effect.RequireRun();
        return new Effect<TRequirements, TFailureMapped, TValue>(
            async (requirements, deadline, cancellationToken) =>
            {
                var exit = await run(requirements, deadline, cancellationToken)
                    .ConfigureAwait(false);
                return exit switch
                {
                    EffectExit<TFailure, TValue>.Succeeded succeeded => new EffectExit<
                        TFailureMapped,
                        TValue
                    >.Succeeded(succeeded.Value),
                    EffectExit<TFailure, TValue>.Failed failed => new EffectExit<
                        TFailureMapped,
                        TValue
                    >.Failed(selector(failed.Failure)),
                    EffectExit<TFailure, TValue>.Defected defected => new EffectExit<
                        TFailureMapped,
                        TValue
                    >.Defected(defected.Exception),
                    EffectExit<TFailure, TValue>.Canceled canceled => new EffectExit<
                        TFailureMapped,
                        TValue
                    >.Canceled
                    {
                        Thrown = canceled.Thrown,
                    },
                };
            }
        );
    }

    /// <summary><see cref="Never"/> で表した到達不能な失敗の、呼び出し側の失敗型への変更</summary>
    /// <remarks>
    /// <paramref name="context"/> は変更後の失敗型を型推論するためだけに使い、実行時の依存関係への使用はなし。
    /// <c>Failed&lt;Never&gt;</c> は「Never を失敗型に持つ Effect が Failed で終了した。」をメッセージに持つ
    /// <see cref="InvalidOperationException"/> の <c>Defected</c> に分類。
    /// </remarks>
    /// <typeparam name="TRequirements">実行に必要な依存関係を提供する型</typeparam>
    /// <typeparam name="TContextRequirements"><paramref name="context"/> が表す依存関係の型</typeparam>
    /// <typeparam name="TFailure">変更後の失敗の型</typeparam>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <param name="effect">失敗型が <see cref="Never"/> の <c>Effect</c></param>
    /// <param name="context">変更後の失敗型を型推論するための値</param>
    /// <returns>依存関係の型を保ち、失敗の型だけを変更した <c>Effect</c></returns>
    /// <exception cref="UninitializedEffectException"><paramref name="effect"/> に実行関数が設定されていない場合</exception>
    public static Effect<TRequirements, TFailure, TValue> WidenFailure<
        TRequirements,
        TContextRequirements,
        TFailure,
        TValue
    >(
        this Effect<TRequirements, Never, TValue> effect,
        EffectContext<TContextRequirements, TFailure> context
    )
        where TRequirements : IEffectRequirements
        where TContextRequirements : IEffectRequirements
    {
        var run = effect.RequireRun();
        return new Effect<TRequirements, TFailure, TValue>(
            async (requirements, deadline, cancellationToken) =>
            {
                var exit = await run(requirements, deadline, cancellationToken)
                    .ConfigureAwait(false);
                return exit switch
                {
                    EffectExit<Never, TValue>.Succeeded succeeded => new EffectExit<
                        TFailure,
                        TValue
                    >.Succeeded(succeeded.Value),
                    EffectExit<Never, TValue>.Failed => new EffectExit<TFailure, TValue>.Defected(
                        new InvalidOperationException(FailedNeverMessage)
                    ),
                    EffectExit<Never, TValue>.Defected defected => new EffectExit<
                        TFailure,
                        TValue
                    >.Defected(defected.Exception),
                    EffectExit<Never, TValue>.Canceled canceled => new EffectExit<
                        TFailure,
                        TValue
                    >.Canceled
                    {
                        Thrown = canceled.Thrown,
                    },
                };
            }
        );
    }

    /// <summary>想定内の失敗が返された場合だけの、別の <c>Effect</c> の実行</summary>
    /// <remarks>
    /// 処理後の失敗型は <paramref name="handler"/> が返す <c>Effect</c> の失敗型。
    /// 全ての失敗を失敗しない <c>Effect</c> で処理すれば、失敗型は <see cref="Never"/> になる。
    /// </remarks>
    /// <typeparam name="TRequirements">実行に必要な依存関係を提供する型</typeparam>
    /// <typeparam name="TFailure">処理する想定内の失敗の型</typeparam>
    /// <typeparam name="TFailureRecovered">処理後の想定内の失敗の型</typeparam>
    /// <typeparam name="TValue">成功の値の型</typeparam>
    /// <param name="effect">失敗を処理する <c>Effect</c></param>
    /// <param name="handler">想定内の失敗から次に実行する <c>Effect</c> を作る関数</param>
    /// <returns>成功、例外、キャンセルは失敗型だけを変えて返し、想定内の失敗だけを <paramref name="handler"/> で処理する <c>Effect</c></returns>
    /// <exception cref="UninitializedEffectException"><paramref name="effect"/> に実行関数が設定されていない場合</exception>
    public static Effect<TRequirements, TFailureRecovered, TValue> Recover<
        TRequirements,
        TFailure,
        TFailureRecovered,
        TValue
    >(
        this Effect<TRequirements, TFailure, TValue> effect,
        Func<TFailure, Effect<TRequirements, TFailureRecovered, TValue>> handler
    )
        where TRequirements : IEffectRequirements
    {
        var run = effect.RequireRun();
        return new Effect<TRequirements, TFailureRecovered, TValue>(
            async (requirements, deadline, cancellationToken) =>
            {
                var exit = await run(requirements, deadline, cancellationToken)
                    .ConfigureAwait(false);
                return exit switch
                {
                    EffectExit<TFailure, TValue>.Failed failed => await handler(failed.Failure)
                        .Run(requirements, deadline, cancellationToken)
                        .ConfigureAwait(false),
                    EffectExit<TFailure, TValue>.Succeeded succeeded => new EffectExit<
                        TFailureRecovered,
                        TValue
                    >.Succeeded(succeeded.Value),
                    EffectExit<TFailure, TValue>.Defected defected => new EffectExit<
                        TFailureRecovered,
                        TValue
                    >.Defected(defected.Exception),
                    EffectExit<TFailure, TValue>.Canceled canceled => new EffectExit<
                        TFailureRecovered,
                        TValue
                    >.Canceled
                    {
                        Thrown = canceled.Thrown,
                    },
                };
            }
        );
    }
}
