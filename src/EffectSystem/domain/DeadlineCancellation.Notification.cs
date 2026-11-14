namespace EffectSystem.Domain;

/// <summary>期限と親の取り消しを一回の非同期通知へ集約する所有</summary>
internal sealed partial class DeadlineCancellation
{
    /// <summary>先着の要求が所有する取り消し通知の開始</summary>
    private void Notify()
    {
        lock (_gate)
        {
            if (_disposed || _notified)
                return;
            _notified = true;
        }

        // 利用側 callback の同期送出を要求した側と native timer へ漏らさないため Cancel は不可
        var notificationCompletion = _source.CancelAsync();
        lock (_gate)
            _notificationCompletion = notificationCompletion;
    }

    /// <summary>親の取り消し通知の中継</summary>
    /// <param name="state">通知元を所有する実行境界</param>
    private static void HandleParent(object? state) => ((DeadlineCancellation)state!).Notify();
}
