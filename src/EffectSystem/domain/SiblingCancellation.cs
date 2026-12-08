namespace EffectSystem.Domain;

/// <summary>並行の組が子へ渡す取り消しの、受け取った取り消しと兄弟の失敗を一回の非同期通知へ集約する所有者</summary>
/// <remarks>利用側 callback の同期送出を、兄弟の失敗を報告した子と受け取った取り消しの要求元へ漏らさない通知</remarks>
internal sealed class SiblingCancellation : IAsyncDisposable
{
    /// <summary>通知の開始の排他制御</summary>
    private readonly object _gate = new();

    /// <summary>全ての子へ取り消しを届ける唯一の取り消し元</summary>
    private readonly CancellationTokenSource _source = new();

    /// <summary>開始した取り消し通知。先着の要求だけが一つ加える</summary>
    private readonly List<Task> _notifications = [];

    /// <summary>受け取った取り消しを所有する通知へ中継する登録</summary>
    private readonly CancellationTokenRegistration _parentRegistration;

    /// <summary>受け取った取り消しを中継する通知元の構築</summary>
    /// <param name="parent">組が受け取った取り消し</param>
    internal SiblingCancellation(CancellationToken parent) =>
        _parentRegistration = parent.UnsafeRegister(HandleParent, this);

    /// <summary>受け取った取り消しか兄弟の失敗による停止通知</summary>
    /// <value>全ての子がそのまま観測する集約済みの唯一の token</value>
    internal CancellationToken Token => _source.Token;

    /// <summary>まだ走っている子への取り消し通知の開始</summary>
    /// <remarks>利用側 callback の同期送出を要求した子と受け取った取り消しの要求元へ漏らさないため、Cancel でなく CancelAsync</remarks>
    internal void Cancel()
    {
        lock (_gate)
        {
            if (_notifications.Count == 0)
                _notifications.Add(_source.CancelAsync());
        }
    }

    /// <summary>中継を止め、所有する通知の完了を回収する非取消の解放</summary>
    /// <remarks>全ての子に合流した後に呼ぶ。中継の登録を外して実行中の中継の完了を待つので、解放の後に通知は始まらない</remarks>
    /// <returns>通知の欠陥も回収した取り消し元の解放の完了</returns>
    /// <exception cref="Exception">所有する通知で発生した欠陥</exception>
    public async ValueTask DisposeAsync()
    {
        await _parentRegistration.DisposeAsync().ConfigureAwait(false);
        Task[] notifications;
        lock (_gate)
            notifications = [.. _notifications];

        try
        {
            foreach (var notification in notifications)
                await notification.ConfigureAwait(false);
        }
        finally
        {
            _source.Dispose();
        }
    }

    /// <summary>受け取った取り消しの通知の中継</summary>
    /// <param name="state">通知元を所有する並行の組</param>
    private static void HandleParent(object? state) => ((SiblingCancellation)state!).Cancel();
}
