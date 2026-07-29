namespace EffectSystem.Testing.Policies;

/// <summary>読み込んだソリューション内で検証する、同期的な値変換インターフェース</summary>
/// <param name="Type">contract の reflection 型</param>
/// <param name="Key"><c>Assembly::MetadataTypeName</c> 形式の許可キー</param>
internal sealed record PurePolicyContract(Type Type, string Key);
