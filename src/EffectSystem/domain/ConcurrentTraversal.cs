namespace EffectSystem.Domain;

/// <summary>同時に走らせる数を限って子を走らせ、全ての子に合流してから終了を決める一回の並行の走査</summary>
/// <remarks>
/// 入力順の子の開始と、成功以外で終えた子が出た後の新しい子の不開始
/// 全ての子の終了を観測した後の組の終了の決定
/// </remarks>
/// <typeparam name="TRequirements">実行に必要な依存関係を提供する型</typeparam>
/// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
/// <typeparam name="TItem">並びの要素の型</typeparam>
/// <typeparam name="TValue">子が成功したときに返す値の型</typeparam>
internal sealed class ConcurrentTraversal<TRequirements, TFailure, TItem, TValue>
    where TRequirements : IEffectRequirements
{
    /// <summary>子の開始と、成功以外の終了の記録の排他制御</summary>
    private readonly object _gate = new();

    /// <summary>実行時に一度だけ列挙した要素</summary>
    private readonly List<TItem> _items;

    /// <summary>要素から子の <c>Effect</c> を作る関数</summary>
    private readonly Func<TItem, Effect<TRequirements, TFailure, TValue>> _body;

    /// <summary>全ての子へ渡す依存関係</summary>
    private readonly TRequirements _requirements;

    /// <summary>全ての子へそのまま渡す境界の絶対期限</summary>
    private readonly Deadline _deadline;

    /// <summary>組が受け取った取り消し</summary>
    private readonly CancellationToken _received;

    /// <summary>受け取った取り消しと兄弟の失敗を全ての子へ届ける通知元</summary>
    private readonly SiblingCancellation _siblings;

    /// <summary>入力順の子の終了。始めなかった子は null</summary>
    private readonly EffectExit<TFailure, TValue>?[] _exits;

    /// <summary>始めた子の位置。始めた順で、入力順に等しい</summary>
    private readonly List<int> _started = [];

    /// <summary>成功以外で終えた子の位置。終えた順</summary>
    private readonly List<int> _unsuccessful = [];

    /// <summary>受け取った取り消しが届く前に成功以外で終えて兄弟を止めた子の位置。終えた順</summary>
    /// <remarks>空でなければ、後から届いた受け取った取り消しはどの子も中断させていない</remarks>
    private readonly List<int> _unsuccessfulBeforeReceived = [];

    /// <summary>一回の実行の並行の走査の準備</summary>
    /// <param name="items">実行時に一度だけ列挙した要素</param>
    /// <param name="body">要素から子の <c>Effect</c> を作る関数</param>
    /// <param name="requirements">全ての子へ渡す依存関係</param>
    /// <param name="deadline">全ての子へそのまま渡す境界の絶対期限</param>
    /// <param name="siblings">受け取った取り消しと兄弟の失敗を全ての子へ届ける通知元</param>
    /// <param name="received">組が受け取った取り消し</param>
    private ConcurrentTraversal(
        List<TItem> items,
        Func<TItem, Effect<TRequirements, TFailure, TValue>> body,
        TRequirements requirements,
        Deadline deadline,
        SiblingCancellation siblings,
        CancellationToken received
    )
    {
        _items = items;
        _body = body;
        _requirements = requirements;
        _deadline = deadline;
        _received = received;
        _siblings = siblings;
        _exits = new EffectExit<TFailure, TValue>?[items.Count];
    }

    /// <summary>各要素から作った子を同時に走らせる数を限って実行し、全ての子に合流してからの組の終了</summary>
    /// <param name="items">処理する要素。実行ごとに一度だけ列挙する</param>
    /// <param name="maxConcurrency">同時に走らせる子の数の上限。1 以上</param>
    /// <param name="body">要素から子の <c>Effect</c> を作る関数</param>
    /// <param name="requirements">全ての子へ渡す依存関係</param>
    /// <param name="deadline">全ての子へそのまま渡す境界の絶対期限</param>
    /// <param name="cancellationToken">組が受け取った取り消し</param>
    /// <returns>全ての子を観測し、子へ伝えた取り消しの通知を回収した後の組の終了。受け取った取り消しにも組にも帰属しない取り消しは、最初に成功以外で終えた子が送出した取り消し例外を運ぶ</returns>
    internal static async ValueTask<EffectExit<TFailure, IReadOnlyList<TValue>>> Run(
        IEnumerable<TItem> items,
        int maxConcurrency,
        Func<TItem, Effect<TRequirements, TFailure, TValue>> body,
        TRequirements requirements,
        Deadline deadline,
        CancellationToken cancellationToken
    )
    {
        var planned = new List<TItem>(items);
        if (planned.Count == 0)
            return new EffectExit<TFailure, IReadOnlyList<TValue>>.Succeeded(new List<TValue>());

        var siblings = new SiblingCancellation(cancellationToken);
        var traversal = new ConcurrentTraversal<TRequirements, TFailure, TItem, TValue>(
            planned,
            body,
            requirements,
            deadline,
            siblings,
            cancellationToken
        );
        await traversal.Join(maxConcurrency).ConfigureAwait(false);
        var exit = traversal.Settle();
        try
        {
            await siblings.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            ResourceUseOutcome<TFailure, IReadOnlyList<TValue>> outcome = exit
                is EffectExit<TFailure, IReadOnlyList<TValue>>.Canceled { Thrown: { } cancellation }
                ? new ResourceUseOutcome<TFailure, IReadOnlyList<TValue>>.Threw(cancellation)
                : new ResourceUseOutcome<TFailure, IReadOnlyList<TValue>>.Returned(exit);
            return new EffectExit<TFailure, IReadOnlyList<TValue>>.Defected(
                new ResourceReleaseException<TFailure, IReadOnlyList<TValue>>(outcome, exception)
            );
        }

        return exit;
    }

    /// <summary>上限の数の作業者による子の実行と、全ての作業者への合流</summary>
    /// <param name="maxConcurrency">同時に走らせる子の数の上限。1 以上</param>
    /// <returns>全ての子の終了を記録した後の完了</returns>
    private async ValueTask Join(int maxConcurrency)
    {
        var workers = new Task[maxConcurrency < _items.Count ? maxConcurrency : _items.Count];
        for (var index = 0; index < workers.Length; index++)
            workers[index] = Work().AsTask();
        foreach (var worker in workers)
            await worker.ConfigureAwait(false);
    }

    /// <summary>始める子が尽きるか取り消しが届くまで、子を一つずつ入力順に始める作業者</summary>
    /// <returns>この作業者が始めた全ての子の終了の記録</returns>
    private async ValueTask Work()
    {
        for (var index = Next(); index >= 0; index = Next())
            Record(index, await RunChild(index).ConfigureAwait(false));
    }

    /// <summary>次に始める子の位置の確保</summary>
    /// <returns>確保した位置。全ての子を始めたか、取り消しが届いた後は -1</returns>
    private int Next()
    {
        lock (_gate)
        {
            var index = _started.Count;
            if (
                index == _items.Count
                || _siblings.Token.IsCancellationRequested
                || _received.IsCancellationRequested
            )
            {
                return -1;
            }
            _started.Add(index);
            return index;
        }
    }

    /// <summary>子一つの、送出した例外を終了として回収する実行</summary>
    /// <param name="index">始める子の位置</param>
    /// <returns>子が返した終了。取り消し例外はその例外を運ぶ <c>Canceled</c>、その他の例外は <c>Defected</c></returns>
    private async ValueTask<EffectExit<TFailure, TValue>> RunChild(int index)
    {
        try
        {
            return await _body(_items[index])
                .Run(_requirements, _deadline, _siblings.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException exception)
        {
            return EffectCancellation.Thrown<TFailure, TValue>(exception);
        }
        catch (Exception exception)
        {
            return new EffectExit<TFailure, TValue>.Defected(exception);
        }
    }

    /// <summary>子の終了の記録と、最初に成功以外で終えた子による兄弟の取り消し</summary>
    /// <param name="index">終えた子の位置</param>
    /// <param name="exit">子の終了</param>
    private void Record(int index, EffectExit<TFailure, TValue> exit)
    {
        _exits[index] = exit;
        if (exit is EffectExit<TFailure, TValue>.Succeeded)
            return;

        lock (_gate)
        {
            if (!_received.IsCancellationRequested)
                _unsuccessfulBeforeReceived.Add(index);
            _unsuccessful.Add(index);
        }
        _siblings.Cancel();
    }

    /// <summary>全ての子を観測した後の組の終了の決定</summary>
    /// <remarks>
    /// 欠陥で終えた子があれば欠陥。複数なら入力順の <see cref="AggregateException"/>
    /// なければ、兄弟の停止より先に受け取った取り消しが成り立ち中断した子があれば取り消し
    /// なければ、最初に成功以外で終えた子の終了。全て成功なら入力順の成功値
    /// </remarks>
    /// <returns>組の終了。帰属しない取り消しで終える組では、最初に成功以外で終えた子が送出した取り消し例外を運ぶ</returns>
    private EffectExit<TFailure, IReadOnlyList<TValue>> Settle()
    {
        var values = new List<TValue>(_exits.Length);
        List<Exception>? defects = null;
        var interrupted = false;
        foreach (var exit in _exits)
        {
            if (exit is EffectExit<TFailure, TValue>.Succeeded succeeded)
                values.Add(succeeded.Value);
            else if (exit is EffectExit<TFailure, TValue>.Defected defected)
                (defects ??= []).Add(defected.Exception);
            else if (exit is null or EffectExit<TFailure, TValue>.Canceled)
                interrupted = true;
        }

        if (defects is not null)
        {
            return new EffectExit<TFailure, IReadOnlyList<TValue>>.Defected(
                defects.Count == 1 ? defects[0] : new AggregateException(defects)
            );
        }

        if (
            interrupted
            && _received.IsCancellationRequested
            && _unsuccessfulBeforeReceived.Count == 0
        )
            return new EffectExit<TFailure, IReadOnlyList<TValue>>.Canceled();

        if (_unsuccessful.Count == 0)
            return new EffectExit<TFailure, IReadOnlyList<TValue>>.Succeeded(values);

        var first = _unsuccessful[0];
        if (_exits[first] is EffectExit<TFailure, TValue>.Failed failed)
            return new EffectExit<TFailure, IReadOnlyList<TValue>>.Failed(failed.Failure);

        return new EffectExit<TFailure, IReadOnlyList<TValue>>.Canceled
        {
            Thrown = (_exits[first] as EffectExit<TFailure, TValue>.Canceled)?.Thrown,
        };
    }
}
