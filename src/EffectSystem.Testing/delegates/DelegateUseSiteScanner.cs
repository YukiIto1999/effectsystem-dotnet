using EffectSystem.Testing.Scanning;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EffectSystem.Testing.Delegates;

/// <summary>純粋核の走査外 delegate 参照 scanner</summary>
internal static class DelegateUseSiteScanner
{
    /// <summary>宣言面走査外にある値返し delegate 参照の列挙</summary>
    /// <param name="source">純粋核 source の semantic compilation</param>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <returns>参照先宣言 key と参照元位置の安定列</returns>
    internal static IReadOnlyList<DelegateUseSite> Scan(
        PureCoreSourceCompilation source,
        PureCoreSourceScan scan
    )
    {
        var declarationTrees = source.Trees.ToHashSet();
        var useSites = new List<DelegateUseSite>();
        foreach (var tree in source.Trees)
        {
            var model = source.Compilation.GetSemanticModel(tree);
            foreach (var reference in References(tree.GetRoot()))
            {
                if (
                    !PureCoreNamespacePolicy.Includes(
                        ContainingNamespace(reference),
                        scan.AdditionalPureNamespaces
                    )
                )
                {
                    continue;
                }

                var resolved = model.GetSymbolInfo(reference).Symbol;
                if (resolved is null)
                    continue;

                var declaration = ReferencedDeclaration(resolved);
                if (
                    !IsExternalDelegateSurface(reference, resolved)
                    || DelegateDeclarationScanner.Includes(
                        declaration,
                        declarationTrees,
                        scan.AdditionalPureNamespaces
                    )
                )
                {
                    continue;
                }

                var key = DelegateLedgerKey.Create(declaration);
                var line = reference.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                var relativePath = Path.GetRelativePath(scan.RepoRoot, tree.FilePath)
                    .Replace('\\', '/');
                useSites.Add(new DelegateUseSite(key, $"{key} <- {relativePath}:{line}"));
            }
        }

        return useSites
            .OrderBy(useSite => useSite.Key, StringComparer.Ordinal)
            .ThenBy(useSite => useSite.Display, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>semantic lookup 対象となる参照式の列挙</summary>
    /// <param name="root">走査する構文木 root</param>
    /// <returns>nameof 内を除いた参照候補</returns>
    internal static IEnumerable<ExpressionSyntax> References(SyntaxNode root)
    {
        foreach (var expression in root.DescendantNodes().OfType<ExpressionSyntax>())
        {
            if (
                expression
                is InvocationExpressionSyntax
                    or MemberAccessExpressionSyntax
                    or MemberBindingExpressionSyntax
                    or ElementAccessExpressionSyntax
            )
            {
                if (!IsWithinNameOf(expression))
                    yield return expression;
                continue;
            }

            if (
                expression is IdentifierNameSyntax identifier
                && identifier.Parent is not MemberBindingExpressionSyntax
                && (
                    identifier.Parent is not MemberAccessExpressionSyntax memberAccess
                    || memberAccess.Expression == identifier
                )
                && !IsWithinNameOf(identifier)
            )
            {
                yield return identifier;
            }
        }
    }

    /// <summary>参照先シンボルが検査対象面を公開するかの判定</summary>
    /// <param name="reference">参照元の式</param>
    /// <param name="surfaceSymbol">constructed 型置換を保持する参照先シンボル</param>
    /// <returns>値返し delegate 面または Lazy Value なら true</returns>
    private static bool IsExternalDelegateSurface(ExpressionSyntax reference, ISymbol surfaceSymbol)
    {
        if (reference is ElementAccessExpressionSyntax && surfaceSymbol is not IPropertySymbol)
            return false;
        if (IsLazyValue(surfaceSymbol))
            return reference is not InvocationExpressionSyntax;

        if (surfaceSymbol is IMethodSymbol method)
        {
            if (reference is InvocationExpressionSyntax)
                return DelegateTypeFacts.ValueReturningDelegates(method.ReturnType).Any();
            if (IsDirectInvocationCallee(reference))
                return false;
            return DelegateTypeFacts.IsValueReturning(method.ReturnType);
        }

        return surfaceSymbol switch
        {
            IFieldSymbol field => DelegateTypeFacts.ValueReturningDelegates(field.Type).Any(),
            IPropertySymbol property => DelegateTypeFacts
                .ValueReturningDelegates(property.Type)
                .Any(),
            _ => false,
        };
    }

    /// <summary>System.Lazy の Value property 判定</summary>
    /// <param name="symbol">参照先の元宣言</param>
    /// <returns>System.Lazy&lt;T&gt;.Value なら true</returns>
    private static bool IsLazyValue(ISymbol symbol) =>
        symbol is IPropertySymbol { Name: "Value", ContainingType: { } containingType }
        && containingType.OriginalDefinition.MetadataName == "Lazy`1"
        && containingType.OriginalDefinition.ContainingNamespace.ToDisplayString() == "System";

    /// <summary>method 参照が同じ invocation の callee かの判定</summary>
    /// <param name="expression">method symbol を参照する式</param>
    /// <returns>直接 invocation の callee 式なら true</returns>
    internal static bool IsDirectInvocationCallee(ExpressionSyntax expression) =>
        expression.Parent is InvocationExpressionSyntax invocation
        && invocation.Expression == expression;

    /// <summary>参照候補が nameof 内にあるかの判定</summary>
    /// <param name="node">判定する参照候補</param>
    /// <returns>nameof の引数内なら true</returns>
    private static bool IsWithinNameOf(SyntaxNode node) =>
        node.Ancestors()
            .OfType<InvocationExpressionSyntax>()
            .Any(invocation =>
                invocation.Expression is IdentifierNameSyntax { Identifier.Text: "nameof" }
                && invocation.ArgumentList.Span.Contains(node.Span)
            );

    /// <summary>参照候補を囲む namespace の構文上の取得</summary>
    /// <param name="node">namespace を取得する参照候補</param>
    /// <returns>入れ子 namespace を連結した完全名</returns>
    internal static string ContainingNamespace(SyntaxNode node) =>
        string.Join(
            ".",
            node.Ancestors()
                .OfType<BaseNamespaceDeclarationSyntax>()
                .Reverse()
                .Select(@namespace => @namespace.Name.ToString())
        );

    /// <summary>reduced method を含む元宣言への正規化</summary>
    /// <param name="symbol">semantic lookup で解決したシンボル</param>
    /// <returns>許可キーを作る基準になる元の宣言</returns>
    internal static ISymbol ReferencedDeclaration(ISymbol symbol) =>
        symbol switch
        {
            IMethodSymbol { ReducedFrom: { } reduced } => reduced.OriginalDefinition,
            _ => symbol.OriginalDefinition,
        };
}
