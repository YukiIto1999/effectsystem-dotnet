namespace EffectSystem.Domain;

/// <summary>実行時の依存関係を必要としない <c>Effect</c> に指定する型</summary>
public sealed record NoRequirements : IEffectRequirements
{
    /// <summary>依存関係を必要としない処理へ渡す共有インスタンス</summary>
    /// <value>状態を持たない共有インスタンス</value>
    public static NoRequirements Shared { get; } = new();
}
