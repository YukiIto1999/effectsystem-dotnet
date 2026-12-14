namespace EffectSystem.Testing.Scanning;

/// <summary>純粋核 namespace の共通判定</summary>
internal static class PureCoreNamespacePolicy
{
    /// <summary>追加指定を含む純粋核判定</summary>
    /// <param name="namespaceName">判定する namespace</param>
    /// <param name="additionalPureNamespaces">追加する純粋 namespace</param>
    /// <returns>純粋核として走査する namespace なら true</returns>
    internal static bool Includes(
        string namespaceName,
        IReadOnlySet<string> additionalPureNamespaces
    ) =>
        IsStandardPureNamespace(namespaceName)
        || IsAdditionalPureNamespace(namespaceName, additionalPureNamespaces);

    /// <summary>layer segment による固定の純粋核判定</summary>
    /// <param name="namespaceName">判定する namespace</param>
    /// <returns>固定規則で純粋核となる namespace なら true</returns>
    private static bool IsStandardPureNamespace(string namespaceName)
    {
        var pure = false;
        foreach (var segment in namespaceName.Split('.'))
        {
            if (segment is "Infrastructure" or "Composition")
                return false;
            if (segment is "Domain" or "Application")
                pure = true;
        }

        return pure;
    }

    /// <summary>追加指定による純粋核判定</summary>
    /// <param name="namespaceName">判定する namespace</param>
    /// <param name="additionalPureNamespaces">追加する純粋 namespace</param>
    /// <returns>追加指定と完全一致または子 namespace なら true</returns>
    private static bool IsAdditionalPureNamespace(
        string namespaceName,
        IReadOnlySet<string> additionalPureNamespaces
    ) =>
        additionalPureNamespaces.Any(prefix =>
            namespaceName.Equals(prefix, StringComparison.Ordinal)
            || namespaceName.StartsWith(prefix + ".", StringComparison.Ordinal)
        );
}
