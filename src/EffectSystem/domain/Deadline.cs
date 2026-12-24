namespace EffectSystem.Domain;

/// <summary>処理の境界で確定して下流へ引き継ぐ、単調時計で計る期限</summary>
/// <remarks>
/// 壁時計の補正で残り時間が飛ばないよう、作成時の単調な時刻からの経過時間で残り時間を計る
/// 単調な時刻は作成に使った時計の中でだけ意味を持つため、残り時間も同じ時計で計る
/// 時計の <see cref="TimeProvider.GetTimestamp" /> が単調で壁時計の補正に従わないことを前提とし、戻る時計では残り時間が飛ぶ
/// プロセスの境界を越えるときは残り時間を渡し、受け側が自分の時計で作り直す
/// </remarks>
public readonly record struct Deadline
{
    /// <summary>時間枠の起点として観測した単調な時刻</summary>
    private readonly long _startTimestamp;

    /// <summary>単調な時刻の起点と時間枠からの期限の構築</summary>
    /// <param name="startTimestamp">時間枠の起点として観測した単調な時刻</param>
    /// <param name="budget">起点から期限までの時間枠</param>
    private Deadline(long startTimestamp, TimeSpan budget)
    {
        _startTimestamp = startTimestamp;
        Budget = budget;
    }

    /// <summary>境界で割り当てた時間枠</summary>
    /// <value>作成時の起点から期限までの符号付きの長さ</value>
    public TimeSpan Budget { get; }

    /// <summary>境界の時計からの期限の作成</summary>
    /// <param name="timeProvider">時間枠の起点を単調な時刻で提供する時計</param>
    /// <param name="budget">起点から期限までの時間枠で、既に超過した期限を表す負の値も含む</param>
    /// <returns>指定された時計の単調な時刻を一度観測して定めた期限</returns>
    public static Deadline FromBudget(TimeProvider timeProvider, TimeSpan budget) =>
        new(timeProvider.GetTimestamp(), budget);

    /// <summary>作成時からの単調な経過時間による残り時間の計算</summary>
    /// <remarks>
    /// 時刻の差を浮動小数点を介さず整数で tick へ換算し、経過時間を負の側へ丸めるので、残り時間は期限に達した時刻からちょうど 0 以下になる
    /// 換算と引き算は <see cref="Int128" /> で行い、時刻の差が <see cref="long" /> を超えても、時刻が戻っても桁あふれしない
    /// </remarks>
    /// <param name="timeProvider">期限の作成に使った時計</param>
    /// <returns>期限の超過後に負となる残り時間で、<see cref="TimeSpan" /> で表せない値は符号を反転しても表せる -<see cref="TimeSpan.MaxValue" /> から <see cref="TimeSpan.MaxValue" /> までに留めた値</returns>
    /// <exception cref="InvalidOperationException">時計の <see cref="TimeProvider.TimestampFrequency" /> が正でない場合で、<see cref="TimeProvider.GetElapsedTime(long)" /> と同じ拒否</exception>
    public TimeSpan Remaining(TimeProvider timeProvider)
    {
        var now = timeProvider.GetTimestamp();
        var frequency = timeProvider.TimestampFrequency;
        if (frequency <= 0)
            throw new InvalidOperationException("時計の TimestampFrequency が正でない。");
        var (quotient, remainder) = Int128.DivRem(
            ((Int128)now - _startTimestamp) * TimeSpan.TicksPerSecond,
            frequency
        );
        var elapsed = remainder < 0 ? quotient - 1 : quotient;
        return TimeSpan.FromTicks(
            (long)Int128.Clamp(Budget.Ticks - elapsed, -long.MaxValue, long.MaxValue)
        );
    }
}
