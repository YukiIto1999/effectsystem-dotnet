using EffectSystem.Testing.Scanning;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Unsafe;

/// <summary>unsafe keyword の source scanner</summary>
internal static class UnsafeKeywordScanner
{
    /// <summary>keyword token 違反の列挙</summary>
    /// <param name="root">走査する構文木 root</param>
    /// <param name="tree">token を含む構文木</param>
    /// <param name="model">namespace を解決する semantic model</param>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <returns>keyword token を anchor とする違反</returns>
    internal static IEnumerable<PureCoreSourceViolation> Scan(
        SyntaxNode root,
        SyntaxTree tree,
        SemanticModel model,
        PureCoreSourceScan scan)
    {
        foreach (var token in root.DescendantTokens())
        {
            var primitive =
                UnsafeSyntaxPrimitiveClassifier.KeywordPrimitive(token);
            if (primitive is not null &&
                PureCoreSyntaxPolicy.Includes(
                    model,
                    token,
                    root,
                    scan))
            {
                yield return PureCoreSourceViolation.At(
                    scan,
                    tree,
                    token,
                    primitive);
            }
        }
    }
}
