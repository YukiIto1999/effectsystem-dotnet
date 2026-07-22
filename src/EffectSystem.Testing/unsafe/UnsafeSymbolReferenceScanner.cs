using EffectSystem.Testing.Scanning;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Unsafe;

/// <summary>unsafe symbol 参照の source scanner</summary>
internal static class UnsafeSymbolReferenceScanner
{
    /// <summary>symbol 参照違反の列挙</summary>
    /// <param name="root">走査する構文木 root</param>
    /// <param name="tree">参照を含む構文木</param>
    /// <param name="model">symbol を解決する semantic model</param>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <param name="symbols">unsafe termination symbols</param>
    /// <returns>symbol 参照を anchor とする違反</returns>
    internal static IEnumerable<PureCoreSourceViolation> Scan(
        SyntaxNode root,
        SyntaxTree tree,
        SemanticModel model,
        PureCoreSourceScan scan,
        UnsafeTerminationSymbols symbols)
    {
        foreach (var expression in
                 PureCoreExpressionReferences.Enumerate(root, model))
        {
            if (!PureCoreSyntaxPolicy.Includes(model, expression, scan))
                continue;

            var primitive = UnsafeReferencePrimitiveClassifier.Primitive(
                model.GetSymbolInfo(expression).Symbol,
                symbols);
            if (primitive is not null)
            {
                yield return PureCoreSourceViolation.At(
                    scan,
                    tree,
                    expression,
                    primitive);
            }
        }
    }
}
