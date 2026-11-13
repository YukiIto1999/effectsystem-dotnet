namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>呼出し先として観測できる Deadline 由来の遅延の流れの要約</summary>
/// <param name="returnsDerived">引数によらず Deadline 由来の値を返すか</param>
/// <param name="returnParameters">戻り値へ流れる引数の bit 集合</param>
/// <param name="sinkParameters">timeout の生成へ流れる引数の bit 集合</param>
/// <param name="replacementParameters">下流へ渡す別の Deadline の生成へ流れる引数の bit 集合</param>
internal sealed class UnitSummary(
    bool returnsDerived,
    ulong returnParameters,
    ulong sinkParameters,
    ulong replacementParameters)
{
    /// <summary>何も流れない要約</summary>
    /// <value>固定点計算の初期値</value>
    internal static UnitSummary Empty { get; } = new(false, 0UL, 0UL, 0UL);

    /// <summary>引数によらず Deadline 由来の値を返すか</summary>
    /// <value>戻り値が Deadline から直接導かれる場合に true</value>
    internal bool ReturnsDerived { get; } = returnsDerived;

    /// <summary>戻り値へ流れる引数の bit 集合</summary>
    /// <value>戻り値に依存する引数の集合</value>
    internal ulong ReturnParameters { get; } = returnParameters;

    /// <summary>timeout の生成へ流れる引数の bit 集合</summary>
    /// <value>遅延として使われる引数の集合</value>
    internal ulong SinkParameters { get; } = sinkParameters;

    /// <summary>下流へ渡す別の Deadline の生成へ流れる引数の bit 集合</summary>
    /// <value>置換される Deadline の材料になる引数の集合</value>
    internal ulong ReplacementParameters { get; } = replacementParameters;

    /// <summary>固定点計算の収束判定のための内容比較</summary>
    /// <param name="other">比較する要約</param>
    /// <returns>全ての流れが一致する場合に true</returns>
    internal bool SameAs(UnitSummary other) =>
        ReturnsDerived == other.ReturnsDerived &&
        ReturnParameters == other.ReturnParameters &&
        SinkParameters == other.SinkParameters &&
        ReplacementParameters == other.ReplacementParameters;
}
