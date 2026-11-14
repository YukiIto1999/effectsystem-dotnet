namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>引数の型が Deadline の値を運ぶ形</summary>
internal enum ParameterShape
{
    /// <summary>Deadline を運ばない型</summary>
    Plain,

    /// <summary>Deadline そのもの</summary>
    Deadline,

    /// <summary>欠如し得る Deadline</summary>
    NullableDeadline,

    /// <summary>実引数の値をそのまま運ぶ型引数か待機結果</summary>
    Carrier,
}
