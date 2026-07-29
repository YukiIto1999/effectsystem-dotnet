namespace EffectSystem.Testing.Policies;

/// <summary>同期的な値変換インターフェースを定義できる名前空間かを判定する</summary>
internal static class PurePolicyNamespacePolicy
{
    /// <summary>Domain segment を持ち外側の効果層を持たないかの判定</summary>
    internal static bool IsDomain(string namespaceName)
    {
        var domain = false;
        foreach (var segment in namespaceName.Split('.'))
        {
            if (segment is "Application" or "Infrastructure" or "Composition")
                return false;
            if (segment == "Domain")
                domain = true;
        }

        return domain;
    }
}
