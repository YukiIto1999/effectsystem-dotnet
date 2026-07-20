namespace EffectSystem.Domain;

/// <summary>要求する依存と想定内の失敗を束ねる効果の生成文脈</summary>
/// <typeparam name="TRequirements">生成する計算が環境から読む要求能力</typeparam>
/// <typeparam name="TFailure">生成する計算の想定内の失敗を表す型</typeparam>
public readonly struct EffectContext<TRequirements, TFailure>
    where TRequirements : IEffectRequirements
{
    /// <summary>与えた値で必ず成功する効果</summary>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="value">成功として返す値</param>
    /// <returns>必ず成功する効果の記述</returns>
    public Effect<TRequirements, TFailure, TValue> Succeed<TValue>(TValue value) =>
        new((_, _) => new ValueTask<EffectExit<TFailure, TValue>>(
            new EffectExit<TFailure, TValue>.Succeeded(value)));

    /// <summary>与えた想定内の失敗で必ず失敗する効果</summary>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="failure">返す想定内の失敗</param>
    /// <returns>必ず失敗する効果の記述</returns>
    public Effect<TRequirements, TFailure, TValue> Fail<TValue>(TFailure failure) =>
        new((_, _) => new ValueTask<EffectExit<TFailure, TValue>>(
            new EffectExit<TFailure, TValue>.Failed(failure)));

    /// <summary>与えた例外を欠陥として持つ効果</summary>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="defect">欠陥として持つ例外</param>
    /// <returns>欠陥で終わる効果の記述</returns>
    public Effect<TRequirements, TFailure, TValue> Defect<TValue>(Exception defect) =>
        new((_, _) => new ValueTask<EffectExit<TFailure, TValue>>(
            new EffectExit<TFailure, TValue>.Defected(defect)));

    /// <summary>同期の純粋な計算の評価を実行時まで遅らせる効果</summary>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="compute">実行時に一度だけ評価する値の生成</param>
    /// <returns>実行時に値を評価して成功する効果の記述</returns>
    public Effect<TRequirements, TFailure, TValue> Sync<TValue>(Func<TValue> compute) =>
        new((_, _) => new ValueTask<EffectExit<TFailure, TValue>>(
            new EffectExit<TFailure, TValue>.Succeeded(compute())));

    /// <summary>例外を想定内の失敗へ畳む副作用の実行</summary>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="body">依存と取り消しを受けて値を返す副作用つきの本体</param>
    /// <param name="onError">本体が送出した例外を想定内の失敗へ写す関数</param>
    /// <returns>成功、想定内の失敗、取り消しのいずれかで終わる効果の記述</returns>
    public Effect<TRequirements, TFailure, TValue> Try<TValue>(
        Func<TRequirements, CancellationToken, ValueTask<TValue>> body,
        Func<Exception, TFailure> onError) =>
        new(async (requirements, cancellationToken) =>
        {
            try
            {
                var value = await body(requirements, cancellationToken).ConfigureAwait(false);
                return new EffectExit<TFailure, TValue>.Succeeded(value);
            }
            catch (OperationCanceledException)
            {
                return new EffectExit<TFailure, TValue>.Canceled();
            }
            catch (Exception exception)
            {
                return new EffectExit<TFailure, TValue>.Failed(onError(exception));
            }
        });

    /// <summary>解放まで一つに閉じた資源の使用</summary>
    /// <typeparam name="TResource">取得する資源の型</typeparam>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="acquire">資源を取得する効果</param>
    /// <param name="release">取得に成功した経路で必ず一度呼ばれる解放処理</param>
    /// <param name="use">取得した資源を用いる効果を作る関数</param>
    /// <returns>取得、使用、解放を閉じた効果の記述</returns>
    public Effect<TRequirements, TFailure, TValue> AcquireRelease<TResource, TValue>(
        Effect<TRequirements, TFailure, TResource> acquire,
        Func<TResource, ValueTask> release,
        Func<TResource, Effect<TRequirements, TFailure, TValue>> use) =>
        new(async (requirements, cancellationToken) =>
        {
            var acquired = await acquire.Run(requirements, cancellationToken).ConfigureAwait(false);
            if (acquired is not EffectExit<TFailure, TResource>.Succeeded succeeded)
                return EffectExitPropagation.PropagateNonSuccess<TFailure, TResource, TValue>(
                    acquired,
                    "成功は終了の伝播の対象でない。");

            var resource = succeeded.Value;
            try
            {
                return await use(resource).Run(requirements, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                await release(resource).ConfigureAwait(false);
            }
        });

    /// <summary>環境の能力から作る効果の持ち上げ</summary>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="read">環境の要求能力から実行する効果を作る関数</param>
    /// <returns>環境を読んで実行する効果の記述</returns>
    public Effect<TRequirements, TFailure, TValue> Access<TValue>(
        Func<TRequirements, Effect<NoRequirements, TFailure, TValue>> read) =>
        new((requirements, cancellationToken) =>
            read(requirements).Run(NoRequirements.Shared, cancellationToken));

    /// <summary>各要素の効果を順に流した成功値の列</summary>
    /// <remarks>成功しなかった要素での後続の打ち切り</remarks>
    /// <typeparam name="TItem">並びの要素の型</typeparam>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="items">効果を適用する要素の並び</param>
    /// <param name="body">要素から実行する効果を作る関数</param>
    /// <returns>全要素の成功値を適用の順に収めた効果の記述</returns>
    public Effect<TRequirements, TFailure, IReadOnlyList<TValue>> Traverse<TItem, TValue>(
        IEnumerable<TItem> items,
        Func<TItem, Effect<TRequirements, TFailure, TValue>> body) =>
        new(async (requirements, cancellationToken) =>
        {
            var collected = new List<TValue>();
            foreach (var item in items)
            {
                var exit = await body(item).Run(requirements, cancellationToken).ConfigureAwait(false);
                if (exit is not EffectExit<TFailure, TValue>.Succeeded succeeded)
                {
                    return EffectExitPropagation.PropagateNonSuccess<
                        TFailure,
                        TValue,
                        IReadOnlyList<TValue>>(
                        exit,
                        "成功は終了の伝播の対象でない。");
                }
                collected.Add(succeeded.Value);
            }

            return new EffectExit<TFailure, IReadOnlyList<TValue>>.Succeeded(collected);
        });
}
