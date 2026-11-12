namespace EffectSystem.Domain;

/// <summary>所有する絶対期限の timer 再設定</summary>
internal sealed partial class DeadlineCancellation
{
    /// <summary>重なった timer 通知を一つの再設定へ合流する排他制御</summary>
    private void Rearm()
    {
        lock (_gate)
        {
            if (_disposed || _expired || _failure is not null)
                return;
            if (_rearming)
            {
                _rearmRequested = true;
                return;
            }
            _rearming = true;
        }

        while (true)
        {
            RearmOnce();
            TaskCompletionSource? stopped;
            lock (_gate)
            {
                if (!_disposed && _rearmRequested && !_expired && _failure is null)
                {
                    _rearmRequested = false;
                    continue;
                }
                _rearming = false;
                stopped = _rearmStopped;
            }
            stopped?.TrySetResult();
            return;
        }
    }

    /// <summary>排他区間外での時計の観測と timer の再設定</summary>
    private void RearmOnce()
    {
        try
        {
            var remaining = _deadline.Remaining(_timeProvider);
            if (remaining > TimeSpan.Zero)
            {
                if (!_timer!.Change(
                    remaining > MaximumTimerSlice ? MaximumTimerSlice : remaining,
                    Timeout.InfiniteTimeSpan))
                {
                    throw new InvalidOperationException("期限用の timer が再設定を拒否した。");
                }
                return;
            }
            lock (_gate)
                _expired = true;
        }
        catch (Exception exception)
        {
            lock (_gate)
                _failure = exception;
        }

        // 利用側 callback の同期送出を timer thread へ漏らさないため Cancel は不可
        var notificationCompletion = _source.CancelAsync();
        lock (_gate)
            _notificationCompletion = notificationCompletion;
    }

    /// <summary>timer の通知時点の絶対期限の再評価</summary>
    /// <param name="state">通知元を所有する実行境界</param>
    private static void HandleTimer(object? state) => ((DeadlineCancellation)state!).Rearm();
}
