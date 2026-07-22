using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Scanning;

/// <summary>構文位置の純粋核判定</summary>
internal static class PureCoreSyntaxPolicy
{
    /// <summary>keyword token の純粋核判定</summary>
    /// <param name="model">namespace symbol を解決する semantic model</param>
    /// <param name="token">判定する keyword token</param>
    /// <param name="root">token を含む構文木 root</param>
    /// <param name="scan">追加 namespace を保持する走査指定</param>
    /// <returns>純粋核 namespace 内なら true</returns>
    internal static bool Includes(
        SemanticModel model,
        SyntaxToken token,
        SyntaxNode root,
        PureCoreSourceScan scan)
    {
        var parent = token.Parent ?? root;
        var declaredSymbol = model.GetDeclaredSymbol(parent);
        return declaredSymbol is not null
            ? PureCoreNamespacePolicy.Includes(
                declaredSymbol.ContainingNamespace?.ToDisplayString() ??
                    string.Empty,
                scan.AdditionalPureNamespaces)
            : Includes(model, parent, scan);
    }

    /// <summary>構文 node の純粋核判定</summary>
    /// <param name="model">namespace symbol を解決する semantic model</param>
    /// <param name="node">判定する構文 node</param>
    /// <param name="scan">追加 namespace を保持する走査指定</param>
    /// <returns>純粋核 namespace 内なら true</returns>
    internal static bool Includes(
        SemanticModel model,
        SyntaxNode node,
        PureCoreSourceScan scan) =>
        PureCoreNamespacePolicy.Includes(
            model.GetEnclosingSymbol(node.SpanStart)?
                .ContainingNamespace?.ToDisplayString() ?? string.Empty,
            scan.AdditionalPureNamespaces);
}
