namespace EffectSystem.Testing.Policies;

/// <summary>同期的な値変換インターフェースと実装範囲の検査結果</summary>
/// <param name="Contracts">読み込んだソリューションで定義された値変換インターフェース</param>
/// <param name="KnownTypeKeys">solution 閉包が所有する全 reflection 型 key</param>
/// <param name="Violations">friend と implementer の閉包違反</param>
internal sealed record PurePolicyContractScan(
    IReadOnlyList<PurePolicyContract> Contracts,
    IReadOnlySet<string> KnownTypeKeys,
    IReadOnlyList<string> Violations
);
