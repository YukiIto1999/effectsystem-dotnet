namespace EffectSystem.Domain;

/// <summary>確定した終了を変更せずに期限超過を記録する実行境界の依存</summary>
public interface IDeadlineDiagnostics
{
    /// <summary>処理の終了時に観測した期限超過の記録</summary>
    /// <param name="deadline">処理の開始時から引き継いだ絶対期限</param>
    /// <param name="overrun">期限から終了の観測までの正の経過時間</param>
    void RecordOverrun(Deadline deadline, TimeSpan overrun);
}
