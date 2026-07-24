namespace EffectSystem.Testing.Callees;

/// <summary>外部メンバーの許可区分に矛盾がないか検査する</summary>
internal static class MetadataCalleeLedgerConsistency
{
    /// <summary>許可区分の重複とメンバーキーの不整合を列挙する</summary>
    /// <param name="ledger">検査する外部メンバーの許可リスト</param>
    /// <returns>重複を除き、序数順に並べた違反</returns>
    internal static IReadOnlyList<string> Violations(
        MetadataCalleeLedger ledger)
    {
        var violations = new List<string>();
        foreach (var type in ledger.UniformTypes.Intersect(
                     ledger.MixedTypes,
                     StringComparer.Ordinal))
        {
            violations.Add($"一様型と混在型の重複: {type}");
        }

        foreach (var type in ledger.UniformTypes.Where(
            type => NamespaceIsAllowed(type, ledger.Namespaces)))
        {
            violations.Add($"namespace 許可に包含される一様型: {type}");
        }

        foreach (var type in ledger.MixedTypes.Where(
            type => NamespaceIsAllowed(type, ledger.Namespaces)))
        {
            violations.Add($"namespace 許可に包含される混在型: {type}");
        }

        foreach (var key in ledger.MixedTypeMembers)
        {
            if (!TrySplitMemberKey(key, out var type))
            {
                violations.Add($"不正な混在型 member key: {key}");
                continue;
            }

            if (!ledger.MixedTypes.Contains(type))
                violations.Add($"MixedTypes に属さない member key: {key}");
        }

        return violations.Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>混在型 member key の分解</summary>
    /// <param name="key">分解する member key</param>
    /// <param name="type">分解した canonical type</param>
    /// <returns>正しい member key なら true</returns>
    private static bool TrySplitMemberKey(string key, out string type)
    {
        var separator = key.IndexOf("::", StringComparison.Ordinal);
        if (separator <= 0 ||
            separator != key.LastIndexOf("::", StringComparison.Ordinal) ||
            separator + 2 == key.Length)
        {
            type = "";
            return false;
        }

        type = key[..separator];
        return true;
    }

    /// <summary>型が、すべてのメンバーを許可した名前空間に属するか判定する</summary>
    /// <param name="canonicalType">判定する canonical type</param>
    /// <param name="namespaces">許可 namespace の集合</param>
    /// <returns>型の名前空間が許可されている場合は <c>true</c></returns>
    private static bool NamespaceIsAllowed(
        string canonicalType,
        IReadOnlySet<string> namespaces)
    {
        var separator = canonicalType.LastIndexOf('.');
        return separator > 0 &&
            namespaces.Contains(canonicalType[..separator]);
    }
}
