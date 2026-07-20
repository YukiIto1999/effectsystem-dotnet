namespace EffectSystem.Domain;

/// <summary>環境から読む要求能力が無いことを表す要求型</summary>
public sealed record NoRequirements : IEffectRequirements
{
    /// <summary>要求の無い計算へ与える唯一の値</summary>
    /// <value>要求能力を持たない共有要求値</value>
    public static NoRequirements Shared { get; } = new();
}
