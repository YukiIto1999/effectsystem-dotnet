using EffectSystem.Testing.Scanning;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EffectSystem.Testing.Unsafe;

/// <summary>unsafe expression の source scanner</summary>
internal static class UnsafeExpressionScanner
{
    /// <summary>expression 違反の列挙</summary>
    /// <param name="root">走査する構文木 root</param>
    /// <param name="tree">expression を含む構文木</param>
    /// <param name="model">operation を解決する semantic model</param>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <param name="symbols">unsafe termination symbols</param>
    /// <returns>expression を anchor とする違反</returns>
    internal static IEnumerable<PureCoreSourceViolation> Scan(
        SyntaxNode root,
        SyntaxTree tree,
        SemanticModel model,
        PureCoreSourceScan scan,
        UnsafeTerminationSymbols symbols)
    {
        foreach (var expression in
                 root.DescendantNodes().OfType<ExpressionSyntax>())
        {
            if (!PureCoreSyntaxPolicy.Includes(model, expression, scan) ||
                PureCoreExpressionReferences.IsWithinNameOf(
                    expression,
                    model))
            {
                continue;
            }

            var operation = model.GetOperation(expression);
            var expressionTypePrimitive =
                UnsafeTypePrimitiveClassifier.Primitive(
                    model.GetTypeInfo(expression).Type,
                    symbols);
            if (expressionTypePrimitive is not null)
            {
                yield return PureCoreSourceViolation.At(
                    scan,
                    tree,
                    expression,
                    expressionTypePrimitive);
            }

            var operationPrimitive =
                UnsafeSyntaxPrimitiveClassifier.ExpressionPrimitive(
                    operation,
                    expression);
            if (operationPrimitive is not null)
            {
                yield return PureCoreSourceViolation.At(
                    scan,
                    tree,
                    expression,
                    operationPrimitive);
            }

            foreach (var method in
                     UnsafeImplicitInvocationMethods.Resolve(operation))
            {
                var primitive =
                    UnsafeMethodPrimitiveClassifier.Primitive(
                        method,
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
}
