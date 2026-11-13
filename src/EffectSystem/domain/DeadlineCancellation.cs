using System.Runtime.ExceptionServices;

namespace EffectSystem.Domain;

/// <summary>親の取り消しと絶対期限の停止要求を集約する単一の通知所有者</summary>
internal sealed partial class DeadlineCancellation : IAsyncDisposable
{
    /// <summary>native timer が受け付ける一回の最大待機時間</summary>
    private static readonly TimeSpan MaximumTimerSlice = TimeSpan.FromMilliseconds(
        uint.MaxValue - 1L
    );

    /// <summary>再設定と解放の排他制御</summary>
    private readonly object _gate = new();

    /// <summary>全ての再設定で保持する絶対期限</summary>
    private readonly Deadline _deadline;

    /// <summary>期限の観測と通知に使用する時計</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>全ての停止要求を下流へ届ける唯一の取り消し元</summary>
    private readonly CancellationTokenSource _source = new();

    /// <summary>native の上限内で再設定する一つの timer</summary>
    private readonly ITimer? _timer;

    /// <summary>親の取り消しを所有する通知へ中継する登録</summary>
    private readonly CancellationTokenRegistration _parentRegistration;

    /// <summary>再設定を終了する解放の開始状態</summary>
    private bool _disposed;

    /// <summary>期限と親のうち先着の要求が開始した一回限りの通知</summary>
    private bool _notified;

    /// <summary>所有者が完了まで待機する一回限りの取り消し通知</summary>
    private Task _notificationCompletion = Task.CompletedTask;

    /// <summary>期限の観測か timer 操作で発生した欠陥</summary>
    private Exception? _failure;

    /// <summary>時計の観測によって確定した期限超過</summary>
    private bool _expired;

    /// <summary>排他区間外で進行中の再設定</summary>
    private bool _rearming;

    /// <summary>進行中の再設定に合流した timer 通知</summary>
    private bool _rearmRequested;

    /// <summary>解放と競合した再設定の終了通知</summary>
    private TaskCompletionSource? _rearmStopped;

    /// <summary>境界で一度だけ作る期限と親の取り消しの通知元</summary>
    /// <param name="deadline">通知の原因となる絶対期限</param>
    /// <param name="timeProvider">期限を観測する時計</param>
    /// <param name="parent">所有する通知へ中継する親の取り消し</param>
    internal DeadlineCancellation(
        Deadline deadline,
        TimeProvider timeProvider,
        CancellationToken parent
    )
    {
        _deadline = deadline;
        _timeProvider = timeProvider;
        _parentRegistration = parent.UnsafeRegister(HandleParent, this);
        try
        {
            _timer = timeProvider.CreateTimer(
                HandleTimer,
                this,
                Timeout.InfiniteTimeSpan,
                Timeout.InfiniteTimeSpan
            );
        }
        catch (Exception exception)
        {
            _failure = exception;
            Notify();
            return;
        }

        Rearm();
    }

    /// <summary>親の取り消しか期限超過か所有者の欠陥による停止通知</summary>
    /// <value>下流がそのまま観測する集約済みの唯一の token</value>
    internal CancellationToken Token => _source.Token;

    /// <summary>所有者の欠陥と区別した期限超過の状態</summary>
    /// <value>時計の観測が期限超過を示した場合に true</value>
    internal bool IsDeadlineExceeded
    {
        get
        {
            lock (_gate)
                return _expired;
        }
    }

    /// <summary>下流の停止を要求した所有者の欠陥</summary>
    /// <value>正常な期限通知では null となる元の例外</value>
    internal Exception? Failure
    {
        get
        {
            lock (_gate)
                return _failure;
        }
    }

    /// <summary>所有する通知の完了を回収する非取消の解放</summary>
    /// <returns>通知の欠陥も回収した取り消し元の解放の完了</returns>
    /// <exception cref="Exception">所有する通知か timer の解放で発生した欠陥</exception>
    public async ValueTask DisposeAsync()
    {
        Task rearmStopped;
        lock (_gate)
        {
            _disposed = true;
            rearmStopped = _rearming
                ? (
                    _rearmStopped ??= new TaskCompletionSource(
                        TaskCreationOptions.RunContinuationsAsynchronously
                    )
                ).Task
                : Task.CompletedTask;
        }

        await _parentRegistration.DisposeAsync().ConfigureAwait(false);
        await rearmStopped.ConfigureAwait(false);
        Task notificationCompletion;
        Exception? failure;
        lock (_gate)
        {
            notificationCompletion = _notificationCompletion;
            failure = _failure;
        }

        try
        {
            if (_timer is not null)
                await _timer.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            failure = CombineFailures(failure, exception);
        }

        try
        {
            await notificationCompletion.ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            failure = CombineFailures(failure, exception);
        }
        finally
        {
            _source.Dispose();
        }

        if (failure is not null)
            ExceptionDispatchInfo.Throw(failure);
    }

    /// <summary>独立した所有者の欠陥を失わない集約</summary>
    /// <param name="previous">先に観測した欠陥</param>
    /// <param name="next">後から観測した欠陥</param>
    /// <returns>元の例外インスタンスを保持する集約結果</returns>
    private static Exception CombineFailures(Exception? previous, Exception next) =>
        previous is null || ReferenceEquals(previous, next)
            ? next
            : new AggregateException(previous, next);
}
