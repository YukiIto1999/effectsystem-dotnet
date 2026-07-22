namespace EffectSystem.Testing.Callees;

/// <summary>metadata callee の閉世界許可規則</summary>
internal static class MetadataCalleeAllowance
{
    /// <summary>metadata callee の許可判定</summary>
    /// <param name="callee">判定する metadata callee</param>
    /// <param name="scan">metadata 走査指定</param>
    /// <param name="ledger">外部 metadata callee の許可台帳</param>
    /// <returns>閉世界台帳で許可されるなら true</returns>
    internal static bool IsAllowed(
        MetadataCallee callee,
        MetadataCalleeScan scan,
        MetadataCalleeLedger ledger)
    {
        var type = callee.DeclaringType;
        if (scan.ScanSetAssemblies.Contains(type.Assembly))
            return false;

        return ledger.Namespaces.Contains(type.Namespace) ||
               ledger.UniformTypes.Contains(type.Canonical) ||
               (ledger.MixedTypes.Contains(type.Canonical) &&
                ledger.MixedTypeMembers.Contains(
                    $"{type.Canonical}::{callee.Member}"));
    }
}
