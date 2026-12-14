namespace EffectSystem.Testing.Callees;

/// <summary>外部メンバーの呼び出しが許可リストに含まれるかの判定</summary>
internal static class MetadataCalleeAllowance
{
    /// <summary>metadata callee の許可判定</summary>
    /// <param name="callee">判定する metadata callee</param>
    /// <param name="scan">metadata 走査指定</param>
    /// <param name="ledger">外部の名前空間、型、メンバーに対する許可リスト</param>
    /// <returns>呼び出し先が許可リストに含まれる場合は <c>true</c></returns>
    internal static bool IsAllowed(
        MetadataCallee callee,
        MetadataCalleeScan scan,
        MetadataCalleeLedger ledger
    )
    {
        var type = callee.DeclaringType;
        if (scan.ScanSetAssemblies.Contains(type.Assembly))
            return false;

        return ledger.Namespaces.Contains(type.Namespace)
            || ledger.UniformTypes.Contains(type.Canonical)
            || (
                ledger.MixedTypes.Contains(type.Canonical)
                && ledger.MixedTypeMembers.Contains($"{type.Canonical}::{callee.Member}")
            );
    }
}
