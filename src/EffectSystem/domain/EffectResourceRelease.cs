using System.Runtime.ExceptionServices;

namespace EffectSystem.Domain;

/// <summary>取得済みの資源の使用後の一回限りの解放</summary>
internal static class EffectResourceRelease
{
    /// <summary>資源の使用後の非取消の解放</summary>
    /// <remarks>
    /// 使用の終了にかかわらず完了まで待機する一回限りの解放
    /// 解放の失敗時に使用の終了を保持する <see cref="ResourceReleaseException{TFailure, TValue}"/> の <c>Defected</c>
    /// 送出された取り消し例外を運ぶ取り消しの終了の、例外として扱う診断と runtime の帰属判定への受け渡し
    /// 解放の成功時に送出元の stack trace を保つ、取り消し以外の使用例外の再送出
    /// </remarks>
    /// <typeparam name="TRequirements">実行に必要な依存関係を提供する型</typeparam>
    /// <typeparam name="TResource">取得した資源の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="requirements">使用の <c>Effect</c> へ渡す依存関係</param>
    /// <param name="resource">使用と解放の対象にする資源</param>
    /// <param name="deadline">解放まで保持する境界の絶対期限</param>
    /// <param name="release">使用の終了後に一回呼び出して待機する解放処理</param>
    /// <param name="use">資源から使用の <c>Effect</c> を作る関数</param>
    /// <param name="cancellationToken">使用だけへ渡す取り消しの通知</param>
    /// <returns>解放の成否を反映した終了</returns>
    /// <exception cref="Exception">解放の成功後に再送出する、取り消し以外の使用例外</exception>
    internal static async ValueTask<EffectExit<TFailure, TValue>> UseThenRelease<
        TRequirements,
        TResource,
        TFailure,
        TValue
    >(
        TRequirements requirements,
        TResource resource,
        Deadline deadline,
        Func<TResource, Deadline, ValueTask> release,
        Func<TResource, Effect<TRequirements, TFailure, TValue>> use,
        CancellationToken cancellationToken
    )
        where TRequirements : IEffectRequirements
    {
        EffectExit<TFailure, TValue>? exit = null;
        Exception? thrown = null;
        try
        {
            exit = await use(resource)
                .Run(requirements, deadline, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException exception)
        {
            exit = EffectCancellation.Thrown<TFailure, TValue>(exception);
        }
        catch (Exception exception)
        {
            thrown = exception;
        }

        var releaseFailure = await Release(release, resource, deadline).ConfigureAwait(false);
        return Settle(exit, thrown, releaseFailure);
    }

    /// <summary>解放例外を値として回収する解放処理の実行</summary>
    /// <typeparam name="TResource">解放する資源の型</typeparam>
    /// <param name="release">呼び出して待機する解放処理</param>
    /// <param name="resource">解放する資源</param>
    /// <param name="deadline">解放の取り消しには使わない元の絶対期限</param>
    /// <returns>解放の成功時に null となる解放例外</returns>
    private static async ValueTask<Exception?> Release<TResource>(
        Func<TResource, Deadline, ValueTask> release,
        TResource resource,
        Deadline deadline
    )
    {
        try
        {
            await release(resource, deadline).ConfigureAwait(false);
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    /// <summary>解放の成否を反映した終了の決定</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="exit">取り消し以外の使用例外の送出時に null となる使用の終了</param>
    /// <param name="thrown">使用の終了返却時に null となる、取り消し以外の使用例外</param>
    /// <param name="releaseFailure">解放の成功時に null となる解放例外</param>
    /// <returns>解放の成否を反映した終了</returns>
    /// <exception cref="Exception">解放の成功後に再送出する、取り消し以外の使用例外</exception>
    private static EffectExit<TFailure, TValue> Settle<TFailure, TValue>(
        EffectExit<TFailure, TValue>? exit,
        Exception? thrown,
        Exception? releaseFailure
    )
    {
        if (releaseFailure is not null)
        {
            ResourceUseOutcome<TFailure, TValue> useOutcome = (thrown, exit) switch
            {
                ({ } exception, _) => new ResourceUseOutcome<TFailure, TValue>.Threw(exception),
                (_, EffectExit<TFailure, TValue>.Canceled { Thrown: { } cancellation }) =>
                    new ResourceUseOutcome<TFailure, TValue>.Threw(cancellation),
                _ => new ResourceUseOutcome<TFailure, TValue>.Returned(exit!),
            };
            return new EffectExit<TFailure, TValue>.Defected(
                new ResourceReleaseException<TFailure, TValue>(useOutcome, releaseFailure)
            );
        }

        if (thrown is not null)
        {
            ExceptionDispatchInfo.Throw(thrown);
        }
        return exit!;
    }
}
