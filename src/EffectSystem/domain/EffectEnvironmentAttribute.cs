namespace EffectSystem.Domain;

/// <summary>実装する依存関係のインターフェースから、コンストラクターとプロパティを生成する型の指定</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class EffectEnvironmentAttribute : Attribute;
