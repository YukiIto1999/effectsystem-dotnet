namespace EffectSystem.Domain;

/// <summary>絶対期限を所有する実行境界での <c>Effect</c> の解釈</summary>
/// <typeparam name="TRequirements">実行する処理に必要な依存関係を提供する型</typeparam>
public sealed class EffectRuntime<TRequirements>
    where TRequirements : IEffectRequirements
{
    /// <summary>実行する効果へ提供する依存関係</summary>
    private readonly TRequirements _requirements;

    /// <summary>期限の通知と終了時の観測に使う時計</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>終了時の期限超過を記録する依存</summary>
    private readonly IDeadlineDiagnostics _diagnostics;

    /// <summary>実行境界の依存を明示した runtime の構築</summary>
    /// <param name="requirements">実行する効果へ渡す依存関係</param>
    /// <param name="timeProvider">期限を観測する時計</param>
    /// <param name="diagnostics">終了時の期限超過を記録する実装</param>
    public EffectRuntime(
        TRequirements requirements,
        TimeProvider timeProvider,
        IDeadlineDiagnostics diagnostics
    )
    {
        _requirements = requirements;
        _timeProvider = timeProvider;
        _diagnostics = diagnostics;
    }

    /// <summary>絶対期限を下流へ渡す効果の実行</summary>
    /// <remarks>
    /// 親の取り消しを優先する中断原因の帰属
    /// 期限超過後も書き換えない確定済みの成功・想定内失敗・欠陥
    /// 期限超過後も完了まで待機する非取消の後始末
    /// 親の取り消しによる callback の欠陥を要求元へ漏らさない単一通知元の非同期中継
    /// </remarks>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">成功の値の型</typeparam>
    /// <param name="effect">実行する効果</param>
    /// <param name="deadline">境界で確定した絶対期限</param>
    /// <param name="onDeadlineExceeded">この境界の期限超過を想定内の失敗へ写す関数</param>
    /// <param name="cancellationToken">親が通知する取り消し</param>
    /// <returns>中断の帰属を判定した四つの終了のいずれか</returns>
    public async ValueTask<EffectExit<TFailure, TValue>> Run<TFailure, TValue>(
        Effect<TRequirements, TFailure, TValue> effect,
        Deadline deadline,
        Func<Deadline, TFailure> onDeadlineExceeded,
        CancellationToken cancellationToken
    )
    {
        EffectExit<TFailure, TValue>? exit = null;
        try
        {
            var owner = new DeadlineCancellation(deadline, _timeProvider, cancellationToken);
            await using (owner.ConfigureAwait(false))
            {
                try
                {
                    exit = await Execute(
                            effect,
                            deadline,
                            onDeadlineExceeded,
                            owner,
                            cancellationToken,
                            owner.Token
                        )
                        .ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    exit = new EffectExit<TFailure, TValue>.Defected(exception);
                }
            }
        }
        catch (Exception exception)
        {
            if (exit is null)
                exit = new EffectExit<TFailure, TValue>.Defected(exception);
            else if (
                exit is not EffectExit<TFailure, TValue>.Defected defect
                || !ReferenceEquals(defect.Exception, exception)
            )
            {
                exit = new EffectExit<TFailure, TValue>.Defected(
                    new ResourceReleaseException<TFailure, TValue>(
                        new ResourceUseOutcome<TFailure, TValue>.Returned(exit),
                        exception
                    )
                );
            }
        }

        return ObserveOverrun(exit, deadline);
    }

    /// <summary>使用例外の出所を保つ取り消しの帰属判定</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">成功の値の型</typeparam>
    /// <param name="effect">実行する効果</param>
    /// <param name="deadline">下流へ渡す絶対期限</param>
    /// <param name="onDeadlineExceeded">期限超過時の失敗を作る関数</param>
    /// <param name="owner">この境界の期限と親の取り消しを集約する通知元</param>
    /// <param name="parentToken">親の取り消しの状態</param>
    /// <param name="cancellationToken">通知元が親と期限の取り消しを集約した取り消し</param>
    /// <returns>使用の終了を分類した結果</returns>
    private async ValueTask<EffectExit<TFailure, TValue>> Execute<TFailure, TValue>(
        Effect<TRequirements, TFailure, TValue> effect,
        Deadline deadline,
        Func<Deadline, TFailure> onDeadlineExceeded,
        DeadlineCancellation owner,
        CancellationToken parentToken,
        CancellationToken cancellationToken
    )
    {
        EffectExit<TFailure, TValue> exit;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            exit = await effect
                .Run(_requirements, deadline, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException exception)
        {
            return ResolveCancellation<TFailure, TValue>(
                deadline,
                onDeadlineExceeded,
                owner,
                null,
                exception,
                parentToken
            );
        }

        return exit is EffectExit<TFailure, TValue>.Canceled canceled
            ? ResolveCancellation(deadline, onDeadlineExceeded, owner, canceled, null, parentToken)
            : exit;
    }

    /// <summary>親を優先した取り消し原因の終了への対応付け</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">成功の値の型</typeparam>
    /// <param name="deadline">この境界の絶対期限</param>
    /// <param name="onDeadlineExceeded">期限超過時の失敗を作る関数</param>
    /// <param name="owner">期限の通知状態を所有する値</param>
    /// <param name="canceled">例外の送出時に null となる元の取り消し終了</param>
    /// <param name="exception">終了値の返却時に null となる元の取り消し例外</param>
    /// <param name="cancellationToken">優先して判定する親の取り消し</param>
    /// <returns>原因の帰属に従う終了</returns>
    private static EffectExit<TFailure, TValue> ResolveCancellation<TFailure, TValue>(
        Deadline deadline,
        Func<Deadline, TFailure> onDeadlineExceeded,
        DeadlineCancellation owner,
        EffectExit<TFailure, TValue>.Canceled? canceled,
        OperationCanceledException? exception,
        CancellationToken cancellationToken
    )
    {
        if (cancellationToken.IsCancellationRequested)
            return canceled ?? new EffectExit<TFailure, TValue>.Canceled();

        if (owner.Failure is { } failure)
            return new EffectExit<TFailure, TValue>.Defected(failure);

        return owner.IsDeadlineExceeded
            ? new EffectExit<TFailure, TValue>.Failed(onDeadlineExceeded(deadline))
            : new EffectExit<TFailure, TValue>.Defected(
                new UnattributedCancellationException(exception)
            );
    }

    /// <summary>確定した終了を保つ期限超過の記録</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">成功の値の型</typeparam>
    /// <param name="exit">既に確定した終了</param>
    /// <param name="deadline">処理の開始時から保持した絶対期限</param>
    /// <returns>診断の成否を反映して元の終了を保持する結果</returns>
    private EffectExit<TFailure, TValue> ObserveOverrun<TFailure, TValue>(
        EffectExit<TFailure, TValue> exit,
        Deadline deadline
    )
    {
        try
        {
            var remaining = deadline.Remaining(_timeProvider);
            if (remaining < TimeSpan.Zero)
                _diagnostics.RecordOverrun(deadline, -remaining);
        }
        catch (Exception exception)
        {
            return new EffectExit<TFailure, TValue>.Defected(
                new DeadlineDiagnosticsException<TFailure, TValue>(exit, exception)
            );
        }
        return exit;
    }
}
