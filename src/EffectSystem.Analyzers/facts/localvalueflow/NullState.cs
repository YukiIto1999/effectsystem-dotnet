namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>到達する定義値の式から証明できた変数の null の有無</summary>
internal enum NullState
{
    /// <summary>null と null でない値のどちらも届き得るか式の形から決められない状態</summary>
    Unknown,

    /// <summary>届く定義値が全て null と証明できた状態</summary>
    Null,

    /// <summary>届く定義値が全て null でないと証明できた状態</summary>
    Present,
}
