using EffectSystem.Testing.Scanning;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EffectSystem.Testing.Unsafe;

/// <summary>unsafe 明示型構文の source scanner</summary>
internal static class UnsafeTypeSyntaxScanner
{
    /// <summary>明示型構文違反の列挙</summary>
    /// <param name="root">走査する構文木 root</param>
    /// <param name="tree">type syntax を含む構文木</param>
    /// <param name="model">type を解決する semantic model</param>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <param name="symbols">unsafe termination symbols</param>
    /// <returns>type syntax を anchor とする違反</returns>
    internal static IEnumerable<PureCoreSourceViolation> Scan(
        SyntaxNode root,
        SyntaxTree tree,
        SemanticModel model,
        PureCoreSourceScan scan,
        UnsafeTerminationSymbols symbols)
    {
        foreach (var type in root.DescendantNodes().OfType<TypeSyntax>())
        {
            if (!PureCoreSyntaxPolicy.Includes(model, type, scan) ||
                PureCoreExpressionReferences.IsWithinNameOf(type, model))
            {
                continue;
            }

            var primitive = UnsafeTypePrimitiveClassifier.Primitive(
                model.GetTypeInfo(type).Type,
                symbols);
            if (primitive is not null)
            {
                yield return PureCoreSourceViolation.At(
                    scan,
                    tree,
                    type,
                    primitive);
            }
        }
    }
}
