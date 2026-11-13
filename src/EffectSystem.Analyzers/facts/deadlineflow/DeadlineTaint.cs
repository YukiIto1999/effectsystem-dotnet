namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>値が Deadline から導かれた遅延か、どの引数に依存するかの記録</summary>
internal readonly struct DeadlineTaint
{
    /// <summary>値が Deadline の <c>Remaining</c> か <c>At</c> から直接導かれたかの判定</summary>
    /// <value>Deadline 由来の値なら true</value>
    internal bool Intrinsic { get; }

    /// <summary>値が依存する引数の序数を bit で表した集合</summary>
    /// <value>64 未満の序数だけを追跡する集合</value>
    internal ulong Parameters { get; }

    /// <summary>値の由来と依存する引数の組</summary>
    /// <param name="intrinsic">Deadline から直接導かれた値なら true</param>
    /// <param name="parameters">値が依存する引数の bit 集合</param>
    internal DeadlineTaint(bool intrinsic, ulong parameters)
    {
        Intrinsic = intrinsic;
        Parameters = parameters;
    }

    /// <summary>Deadline にも引数にも依存しない値</summary>
    /// <value>由来を持たない値</value>
    internal static DeadlineTaint None => default;

    /// <summary>Deadline から直接導かれた値</summary>
    /// <value>引数に依存しない Deadline 由来の値</value>
    internal static DeadlineTaint Derived => new(true, 0UL);

    /// <summary>指定した序数の引数だけに依存する値</summary>
    /// <param name="ordinal">依存する引数の序数</param>
    /// <returns>追跡できる序数なら引数への依存、そうでなければ由来を持たない値</returns>
    internal static DeadlineTaint OfParameter(int ordinal) =>
        ordinal is >= 0 and < 64 ? new DeadlineTaint(false, 1UL << ordinal) : None;

    /// <summary>引数の bit 集合が序数を含むかの判定</summary>
    /// <param name="mask">引数の bit 集合</param>
    /// <param name="ordinal">判定する引数の序数</param>
    /// <returns>集合が序数を含むなら true</returns>
    internal static bool Contains(ulong mask, int ordinal) =>
        ordinal is >= 0 and < 64 && (mask & (1UL << ordinal)) != 0;

    /// <summary>二つの値の由来の合成</summary>
    /// <param name="other">合成する値の由来</param>
    /// <returns>どちらかの由来を持つ値</returns>
    internal DeadlineTaint Union(DeadlineTaint other) =>
        new(Intrinsic || other.Intrinsic, Parameters | other.Parameters);
}
