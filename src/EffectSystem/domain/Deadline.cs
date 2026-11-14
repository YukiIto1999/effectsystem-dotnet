namespace EffectSystem.Domain;

/// <summary>処理の境界で確定して下流へ引き継ぐ絶対期限</summary>
/// <param name="At">処理に割り当てた時間枠の終端</param>
public readonly record struct Deadline(DateTimeOffset At)
{
    /// <summary>境界の時計からの絶対期限の作成</summary>
    /// <param name="timeProvider">時間枠の起点を提供する時計</param>
    /// <param name="budget">起点から期限までの時間枠</param>
    /// <returns>指定された時計を一度観測して定めた絶対期限</returns>
    /// <exception cref="ArgumentOutOfRangeException">絶対時刻として表現できない時間枠</exception>
    public static Deadline FromBudget(TimeProvider timeProvider, TimeSpan budget) =>
        new(timeProvider.GetUtcNow() + budget);

    /// <summary>現在時刻から絶対期限までの残り時間の計算</summary>
    /// <param name="timeProvider">現在時刻を提供する時計</param>
    /// <returns>期限の超過後に負となる残り時間</returns>
    public TimeSpan Remaining(TimeProvider timeProvider) => At - timeProvider.GetUtcNow();
}
