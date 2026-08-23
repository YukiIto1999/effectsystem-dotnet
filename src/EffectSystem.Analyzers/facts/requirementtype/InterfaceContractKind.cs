namespace EffectSystem.Analyzers.Facts.RequirementType;

/// <summary>interface が表す契約の種類</summary>
internal enum InterfaceContractKind
{
    /// <summary>外部状態や実行環境への依存関係の提供</summary>
    Capability,

    /// <summary>列挙や値の読み取りへの使用</summary>
    DataCarrier,

    /// <summary>同期的な比較や値変換だけの表現</summary>
    PurePolicy,
}
