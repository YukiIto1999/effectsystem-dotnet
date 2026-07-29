namespace EffectSystem.Testing.Policies;

/// <summary>solution 閉包で検証する純粋方針 contract</summary>
/// <param name="Type">contract の reflection 型</param>
/// <param name="Key"><c>Assembly::MetadataTypeName</c> 形式の台帳 key</param>
internal sealed record PurePolicyContract(Type Type, string Key);
