namespace EffectSystem.Domain;

/// <summary>依存関係と失敗の型を指定して <see cref="Effect{TRequirements, TFailure, TValue}"/> を作るファクトリ</summary>
/// <typeparam name="TRequirements">作成する処理に必要な依存関係を提供する型</typeparam>
/// <typeparam name="TFailure">作成する処理の想定内の失敗を表す型</typeparam>
public readonly struct EffectContext<TRequirements, TFailure>
    where TRequirements : IEffectRequirements
{
    /// <summary>指定された値で成功する <c>Effect</c> の作成</summary>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="value">成功として返す値</param>
    /// <returns>実行時に指定された値で成功する <c>Effect</c></returns>
    public Effect<TRequirements, TFailure, TValue> Succeed<TValue>(TValue value) =>
        new(
            (_, _, _) =>
                new ValueTask<EffectExit<TFailure, TValue>>(
                    new EffectExit<TFailure, TValue>.Succeeded(value)
                )
        );

    /// <summary>指定された想定内の失敗を返す <c>Effect</c> の作成</summary>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="failure">返す想定内の失敗</param>
    /// <returns>実行時に指定された失敗を返す <c>Effect</c></returns>
    public Effect<TRequirements, TFailure, TValue> Fail<TValue>(TFailure failure) =>
        new(
            (_, _, _) =>
                new ValueTask<EffectExit<TFailure, TValue>>(
                    new EffectExit<TFailure, TValue>.Failed(failure)
                )
        );

    /// <summary>指定された例外を予期しない失敗として返す <c>Effect</c> の作成</summary>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="defect">予期しない失敗として返す例外</param>
    /// <returns>実行時に <c>Defected</c> を返す <c>Effect</c></returns>
    public Effect<TRequirements, TFailure, TValue> Defect<TValue>(Exception defect) =>
        new(
            (_, _, _) =>
                new ValueTask<EffectExit<TFailure, TValue>>(
                    new EffectExit<TFailure, TValue>.Defected(defect)
                )
        );

    /// <summary>同期処理の呼び出しを実行時まで遅らせる <c>Effect</c> の作成</summary>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="compute">実行時に 1 回呼び出して値を取得する関数</param>
    /// <returns><paramref name="compute"/> の戻り値で成功する <c>Effect</c></returns>
    public Effect<TRequirements, TFailure, TValue> Sync<TValue>(Func<TValue> compute) =>
        new(
            (_, _, cancellationToken) =>
                new ValueTask<EffectExit<TFailure, TValue>>(
                    cancellationToken.IsCancellationRequested
                        ? EffectCancellation.Requested<TFailure, TValue>(cancellationToken)
                        : new EffectExit<TFailure, TValue>.Succeeded(compute())
                )
        );

    /// <summary>非同期の外部処理を記述する <c>Effect</c> の作成</summary>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="body">境界の絶対期限を下流へ渡す外部処理</param>
    /// <param name="onError">取り消し以外の外部例外を想定内の失敗へ変換する関数</param>
    /// <returns>取り消しの帰属判定を runtime へ委ねる <c>Effect</c></returns>
    public Effect<TRequirements, TFailure, TValue> Try<TValue>(
        Func<TRequirements, Deadline, CancellationToken, ValueTask<TValue>> body,
        Func<Exception, TFailure> onError
    ) =>
        new(
            async (requirements, deadline, cancellationToken) =>
            {
                if (cancellationToken.IsCancellationRequested)
                    return EffectCancellation.Requested<TFailure, TValue>(cancellationToken);
                try
                {
                    var value = await body(requirements, deadline, cancellationToken)
                        .ConfigureAwait(false);
                    return new EffectExit<TFailure, TValue>.Succeeded(value);
                }
                catch (OperationCanceledException exception)
                {
                    return EffectCancellation.Thrown<TFailure, TValue>(exception);
                }
                catch (Exception exception)
                {
                    return new EffectExit<TFailure, TValue>.Failed(onError(exception));
                }
            }
        );

    /// <summary>リソースの取得、使用、解放の一つの <c>Effect</c> への集約</summary>
    /// <remarks>
    /// 使用の取り消し後も完了まで待機する非取消の解放
    /// 取得時から解放まで保持する境界の絶対期限
    /// 解放の失敗時に使用の終了を <see cref="ResourceReleaseException{TFailure, TValue}.UseOutcome"/> に保持する <c>Defected</c>
    /// 解放の成功時に送出元の stack trace を保つ、取り消し以外の使用例外の再送出
    /// </remarks>
    /// <typeparam name="TResource">取得する資源の型</typeparam>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="acquire">リソースを取得する <c>Effect</c></param>
    /// <param name="release">元の絶対期限を受け取る一回限りの非取消の解放処理</param>
    /// <param name="use">取得したリソースを使う <c>Effect</c> を作る関数</param>
    /// <returns>取得に成功した場合だけ使用と解放へ進む <c>Effect</c></returns>
    public Effect<TRequirements, TFailure, TValue> AcquireRelease<TResource, TValue>(
        Effect<TRequirements, TFailure, TResource> acquire,
        Func<TResource, Deadline, ValueTask> release,
        Func<TResource, Effect<TRequirements, TFailure, TValue>> use
    ) =>
        new(
            async (requirements, deadline, cancellationToken) =>
            {
                var acquired = await acquire
                    .Run(requirements, deadline, cancellationToken)
                    .ConfigureAwait(false);
                if (acquired is not EffectExit<TFailure, TResource>.Succeeded succeeded)
                    return EffectExitPropagation.PropagateNonSuccess<TFailure, TResource, TValue>(
                        acquired,
                        "成功は終了の伝播の対象でない。"
                    );

                return await EffectResourceRelease
                    .UseThenRelease(
                        requirements,
                        succeeded.Value,
                        deadline,
                        release,
                        use,
                        cancellationToken
                    )
                    .ConfigureAwait(false);
            }
        );

    /// <summary>実行環境の依存関係からの、追加の依存関係を必要としない <c>Effect</c> の取得</summary>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="read">実行環境から、実行する <c>Effect</c> を作る関数</param>
    /// <returns>実行時に依存関係を <paramref name="read"/> へ渡す <c>Effect</c></returns>
    public Effect<TRequirements, TFailure, TValue> Access<TValue>(
        Func<TRequirements, Effect<NoRequirements, TFailure, TValue>> read
    ) =>
        new(
            (requirements, deadline, cancellationToken) =>
                cancellationToken.IsCancellationRequested
                    ? new ValueTask<EffectExit<TFailure, TValue>>(
                        EffectCancellation.Requested<TFailure, TValue>(cancellationToken)
                    )
                    : read(requirements).Run(NoRequirements.Shared, deadline, cancellationToken)
        );

    /// <summary>各要素から作った <c>Effect</c> を順番に実行しての成功値の収集</summary>
    /// <remarks>成功以外の結果が返された時点で終了し、残りの要素は処理なし</remarks>
    /// <typeparam name="TItem">並びの要素の型</typeparam>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="items">処理する要素</param>
    /// <param name="body">各要素から実行する <c>Effect</c> を作る関数</param>
    /// <returns>すべて成功した場合は入力順の成功値を返す <c>Effect</c></returns>
    public Effect<TRequirements, TFailure, IReadOnlyList<TValue>> Traverse<TItem, TValue>(
        IEnumerable<TItem> items,
        Func<TItem, Effect<TRequirements, TFailure, TValue>> body
    ) =>
        new(
            async (requirements, deadline, cancellationToken) =>
            {
                var collected = new List<TValue>();
                foreach (var item in items)
                {
                    var exit = await body(item)
                        .Run(requirements, deadline, cancellationToken)
                        .ConfigureAwait(false);
                    if (exit is not EffectExit<TFailure, TValue>.Succeeded succeeded)
                    {
                        return EffectExitPropagation.PropagateNonSuccess<
                            TFailure,
                            TValue,
                            IReadOnlyList<TValue>
                        >(exit, "成功は終了の伝播の対象でない。");
                    }
                    collected.Add(succeeded.Value);
                }

                return new EffectExit<TFailure, IReadOnlyList<TValue>>.Succeeded(collected);
            }
        );

    /// <summary>各要素から作った <c>Effect</c> を、同時に走らせる数を限って並行に実行しての成功値の収集</summary>
    /// <remarks>
    /// 構築時でなく実行ごとに一度だけの要素の列挙と、入力順の子の開始
    /// <paramref name="maxConcurrency"/> を超えない同時に走る子の数と、完了順でなく入力順の成功値
    /// 受け取った絶対期限と、組が所有して受け取った取り消しを中継する一つの取り消しの、全ての子への受け渡し
    /// 成功以外で終えた子が出た後の、まだ始めていない子の不開始、走っている兄弟への取り消し、全ての子の終了の待機
    /// 欠陥で終えた子があれば欠陥(複数なら入力順の <see cref="AggregateException"/>)、なければ受け取った取り消しの下で中断した子があれば取り消し、なければ最初に成功以外で終えた子の終了による組の終了
    /// 子が送出した取り消し例外のその子の取り消しとしての扱いと、その他の例外のその子の欠陥としての扱い
    /// 帰属しない取り消しで終える組での、最初に成功以外で終えた子が送出した取り消し例外の、runtime の帰属判定への受け渡し
    /// 子へ伝えた取り消しの callback の失敗時の、組の終了を <see cref="ResourceReleaseException{TFailure, TValue}.UseOutcome"/> に保つ <c>Defected</c>
    /// </remarks>
    /// <typeparam name="TItem">並びの要素の型</typeparam>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="items">処理する要素</param>
    /// <param name="maxConcurrency">同時に走らせる子の数の上限。1 以上</param>
    /// <param name="body">各要素から実行する <c>Effect</c> を作る関数</param>
    /// <returns>すべて成功した場合は入力順の成功値を返す <c>Effect</c></returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxConcurrency"/> が 1 未満の場合</exception>
    public Effect<TRequirements, TFailure, IReadOnlyList<TValue>> TraverseConcurrent<TItem, TValue>(
        IEnumerable<TItem> items,
        int maxConcurrency,
        Func<TItem, Effect<TRequirements, TFailure, TValue>> body
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxConcurrency, 1);
        return new(
            (requirements, deadline, cancellationToken) =>
                ConcurrentTraversal<TRequirements, TFailure, TItem, TValue>.Run(
                    items,
                    maxConcurrency,
                    body,
                    requirements,
                    deadline,
                    cancellationToken
                )
        );
    }
}
