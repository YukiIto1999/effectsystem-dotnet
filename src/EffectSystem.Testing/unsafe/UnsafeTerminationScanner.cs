using EffectSystem.Testing.Scanning;

namespace EffectSystem.Testing.Unsafe;

/// <summary>unsafe 終端規則の source scanner</summary>
internal static class UnsafeTerminationScanner
{
    /// <summary>unsafe 終端規則違反の列挙</summary>
    /// <param name="source">純粋核 source の semantic compilation</param>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <returns>source 位置を保持する unsafe 違反</returns>
    internal static IReadOnlyList<PureCoreSourceViolation> Scan(
        PureCoreSourceCompilation source,
        PureCoreSourceScan scan)
    {
        var symbols = UnsafeTerminationSymbols.Resolve(source.Compilation);
        var violations = new List<PureCoreSourceViolation>();

        foreach (var tree in source.Trees)
        {
            var model = source.Compilation.GetSemanticModel(tree);
            var root = tree.GetRoot();

            violations.AddRange(UnsafeSymbolReferenceScanner.Scan(
                root,
                tree,
                model,
                scan,
                symbols));
            violations.AddRange(UnsafeExpressionScanner.Scan(
                root,
                tree,
                model,
                scan,
                symbols));
            violations.AddRange(UnsafeFunctionPointerScanner.ScanInvocations(
                root,
                tree,
                model,
                scan));
            violations.AddRange(UnsafeNativeDeclarationScanner.Scan(
                root,
                tree,
                model,
                scan));
            violations.AddRange(UnsafeTypeSyntaxScanner.Scan(
                root,
                tree,
                model,
                scan,
                symbols));
            violations.AddRange(UnsafeFunctionPointerScanner.ScanTypes(
                root,
                tree,
                model,
                scan));
            violations.AddRange(UnsafeKeywordScanner.Scan(
                root,
                tree,
                model,
                scan));
        }

        return violations;
    }
}
