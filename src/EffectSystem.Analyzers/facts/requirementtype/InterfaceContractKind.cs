namespace EffectSystem.Analyzers.Facts.RequirementType;

/// <summary>interface が表す契約の種類</summary>
internal enum InterfaceContractKind
{
    /// <summary>副作用または外部状態への到達能力</summary>
    Capability,

    /// <summary>値を運ぶ標準 data carrier</summary>
    DataCarrier,

    /// <summary>同期値変換だけを表す純粋方針</summary>
    PurePolicy,
}
