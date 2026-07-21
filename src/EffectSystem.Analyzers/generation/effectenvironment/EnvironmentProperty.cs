namespace EffectSystem.Analyzers.Generation.EffectEnvironment;

/// <summary>要求能力プロパティの生成記述</summary>
/// <param name="Name">生成するプロパティ名</param>
/// <param name="Type">生成するプロパティの型名</param>
/// <param name="ParameterName">構築引数に使う名前</param>
internal sealed record EnvironmentProperty(
    string Name,
    string Type,
    string ParameterName);
