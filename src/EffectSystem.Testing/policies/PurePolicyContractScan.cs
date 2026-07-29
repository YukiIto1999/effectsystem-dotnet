namespace EffectSystem.Testing.Policies;

/// <summary>純粋方針 contract と閉包違反の走査結果</summary>
/// <param name="Contracts">solution 閉包が所有する純粋方針 contract</param>
/// <param name="KnownTypeKeys">solution 閉包が所有する全 reflection 型 key</param>
/// <param name="Violations">friend と implementer の閉包違反</param>
internal sealed record PurePolicyContractScan(
    IReadOnlyList<PurePolicyContract> Contracts,
    IReadOnlySet<string> KnownTypeKeys,
    IReadOnlyList<string> Violations);
