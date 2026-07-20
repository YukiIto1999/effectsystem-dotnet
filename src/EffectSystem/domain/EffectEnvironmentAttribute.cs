namespace EffectSystem.Domain;

/// <summary>要求能力の宣言から環境の構築と property を生成する標識</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class EffectEnvironmentAttribute : Attribute;
