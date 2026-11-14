namespace EffectSystem.Domain;

/// <summary>確定済みの終了を保持する期限の観測か超過の診断の失敗</summary>
/// <typeparam name="TFailure">実行した効果の想定内の失敗を表す型</typeparam>
/// <typeparam name="TValue">実行した効果の成功値の型</typeparam>
public sealed class DeadlineDiagnosticsException<TFailure, TValue> : Exception
{
    /// <summary>終了時の観測か診断が送出した例外と元の終了の記録</summary>
    /// <param name="completedExit">観測と診断の前に確定していた終了</param>
    /// <param name="diagnosticsFailure">時計の観測か診断処理が送出した例外</param>
    internal DeadlineDiagnosticsException(
        EffectExit<TFailure, TValue> completedExit,
        Exception diagnosticsFailure
    )
        : base("期限超過の診断に失敗した。", diagnosticsFailure) => CompletedExit = completedExit;

    /// <summary>観測と診断の前に確定していた実行結果</summary>
    /// <value>観測や診断処理の送出例外によって失われない元の終了の同一インスタンス</value>
    public EffectExit<TFailure, TValue> CompletedExit { get; }
}
