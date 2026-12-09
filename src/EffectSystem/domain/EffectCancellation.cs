namespace EffectSystem.Domain;

/// <summary>取り消し例外の、効果の鎖を値で上る取り消しの終了への変換</summary>
/// <remarks>
/// 鎖の各段での例外の投げ直しが段ごとに伸びる stack trace を写す、深さの二乗の割り当てと所要の回避
/// runtime の帰属判定と解放失敗の診断へ届ける、取り消し例外の同一インスタンスの保持
/// </remarks>
internal static class EffectCancellation
{
    /// <summary>送出された取り消し例外を運ぶ取り消しの終了</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="exception">効果の内側で送出された元の取り消し例外</param>
    /// <returns>runtime が送出された例外として帰属を判定する取り消しの終了</returns>
    internal static EffectExit<TFailure, TValue> Thrown<TFailure, TValue>(
        OperationCanceledException exception
    ) => new EffectExit<TFailure, TValue>.Canceled { Thrown = exception };

    /// <summary>実行の前に通知済みの取り消しを運ぶ取り消しの終了</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">成功したときに返す値の型</typeparam>
    /// <param name="cancellationToken">取り消しが通知された token</param>
    /// <returns>通知された token を持つ取り消し例外を運ぶ取り消しの終了</returns>
    internal static EffectExit<TFailure, TValue> Requested<TFailure, TValue>(
        CancellationToken cancellationToken
    ) => Thrown<TFailure, TValue>(new OperationCanceledException(cancellationToken));
}
