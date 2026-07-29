namespace EffectSystem.Testing.Policies;

/// <summary>純粋方針 contract の所有 namespace 判定</summary>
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
