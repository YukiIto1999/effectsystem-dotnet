using EffectSystem.Testing.Scanning;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EffectSystem.Testing.Unsafe;

/// <summary>function pointer 構文の source scanner</summary>
internal static class UnsafeFunctionPointerScanner
{
    /// <summary>function pointer invocation 違反の列挙</summary>
    /// <param name="root">走査する構文木 root</param>
    /// <param name="tree">invocation を含む構文木</param>
    /// <param name="model">callee 型を解決する semantic model</param>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <returns>invocation を anchor とする違反</returns>
    internal static IEnumerable<PureCoreSourceViolation> ScanInvocations(
        SyntaxNode root,
        SyntaxTree tree,
        SemanticModel model,
        PureCoreSourceScan scan)
    {
        foreach (var invocation in
                 root.DescendantNodes()
                     .OfType<InvocationExpressionSyntax>()
                     .Where(invocation =>
                         PureCoreSyntaxPolicy.Includes(
                             model,
                             invocation,
                             scan) &&
                         model.GetTypeInfo(invocation.Expression).Type is
                             IFunctionPointerTypeSymbol))
        {
            yield return PureCoreSourceViolation.At(
                scan,
                tree,
                invocation,
                UnsafeSyntaxPrimitiveClassifier
                    .FunctionPointerInvocation);
        }
    }

    /// <summary>function pointer type 違反の列挙</summary>
    /// <param name="root">走査する構文木 root</param>
    /// <param name="tree">type を含む構文木</param>
    /// <param name="model">namespace を解決する semantic model</param>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <returns>type syntax を anchor とする違反</returns>
    internal static IEnumerable<PureCoreSourceViolation> ScanTypes(
        SyntaxNode root,
        SyntaxTree tree,
        SemanticModel model,
        PureCoreSourceScan scan)
    {
        foreach (var functionPointer in
                 root.DescendantNodes()
                     .OfType<FunctionPointerTypeSyntax>()
                     .Where(functionPointer =>
                         PureCoreSyntaxPolicy.Includes(
                             model,
                             functionPointer,
                             scan)))
        {
            yield return PureCoreSourceViolation.At(
                scan,
                tree,
                functionPointer,
                UnsafeSyntaxPrimitiveClassifier.FunctionPointerType);
        }
    }
}
