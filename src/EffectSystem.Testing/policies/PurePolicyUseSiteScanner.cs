using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using EffectSystem.Testing.Delegates;
using EffectSystem.Testing.Scanning;

namespace EffectSystem.Testing.Policies;

/// <summary>純粋核が参照する走査外 policy と comparer 面の scanner</summary>
internal static class PurePolicyUseSiteScanner
{
    internal static IReadOnlyList<PurePolicySourceFact> Scan(
        PureCoreSourceCompilation source,
        PureCoreSourceScan scan)
    {
        var declarationTrees = source.Trees.ToHashSet();
        var policies = new SourcePurePolicyFacts(source.Compilation);
        var useSites = new List<PurePolicySourceFact>();
        foreach (var tree in source.Trees)
        {
            var model = source.Compilation.GetSemanticModel(tree);
            foreach (var reference in References(tree.GetRoot()))
            {
                if (!PureCoreNamespacePolicy.Includes(
                        DelegateUseSiteScanner.ContainingNamespace(reference),
                        scan.AdditionalPureNamespaces))
                {
                    continue;
                }

                var resolved = model.GetSymbolInfo(reference).Symbol;
                if (resolved is null ||
                    !IsPolicySurface(reference, resolved, policies))
                {
                    continue;
                }

                var declaration = ReferencedDeclaration(reference, resolved);
                if (Includes(
                        declaration,
                        declarationTrees,
                        scan.AdditionalPureNamespaces))
                {
                    continue;
                }

                useSites.Add(Create(declaration, reference, tree, scan));
            }
        }

        return useSites
            .OrderBy(useSite => useSite.Key, StringComparer.Ordinal)
            .ThenBy(useSite => useSite.Display, StringComparer.Ordinal)
            .ToArray();
    }

    private static bool IsPolicySurface(
        ExpressionSyntax reference,
        ISymbol symbol,
        SourcePurePolicyFacts policies)
    {
        if (reference is ElementAccessExpressionSyntax &&
            symbol is not IPropertySymbol)
        {
            return false;
        }

        if (symbol is IMethodSymbol method)
        {
            if (reference is ObjectCreationExpressionSyntax or
                ImplicitObjectCreationExpressionSyntax)
            {
                return policies.ContainsPurePolicy(method.ContainingType);
            }

            if (reference is not InvocationExpressionSyntax &&
                DelegateUseSiteScanner.IsDirectInvocationCallee(reference))
            {
                return false;
            }

            return policies.ContainsPurePolicy(method.ReturnType);
        }

        return symbol switch
        {
            IFieldSymbol field => policies.ContainsPurePolicy(field.Type),
            IPropertySymbol property => policies.ContainsPurePolicy(property.Type),
            _ => false,
        };
    }

    private static IEnumerable<ExpressionSyntax> References(SyntaxNode root) =>
        DelegateUseSiteScanner.References(root)
            .Concat(root.DescendantNodes()
                .OfType<ObjectCreationExpressionSyntax>())
            .Concat(root.DescendantNodes()
                .OfType<ImplicitObjectCreationExpressionSyntax>());

    private static ISymbol ReferencedDeclaration(
        ExpressionSyntax reference,
        ISymbol resolved) =>
        reference is ObjectCreationExpressionSyntax or
            ImplicitObjectCreationExpressionSyntax &&
        resolved is IMethodSymbol { MethodKind: MethodKind.Constructor } constructor
            ? constructor.ContainingType.OriginalDefinition
            : DelegateUseSiteScanner.ReferencedDeclaration(resolved);

    private static bool Includes(
        ISymbol declaration,
        HashSet<SyntaxTree> declarationTrees,
        IReadOnlySet<string> additionalPureNamespaces)
    {
        if (declaration is not INamedTypeSymbol type)
        {
            return DelegateDeclarationScanner.Includes(
                declaration,
                declarationTrees,
                additionalPureNamespaces);
        }

        return PureCoreNamespacePolicy.Includes(
                type.ContainingNamespace.ToDisplayString(),
                additionalPureNamespaces) &&
            type.DeclaringSyntaxReferences.Any(reference =>
                declarationTrees.Contains(reference.SyntaxTree));
    }

    private static PurePolicySourceFact Create(
        ISymbol declaration,
        SyntaxNode reference,
        SyntaxTree tree,
        PureCoreSourceScan scan)
    {
        var key = PurePolicyLedgerKey.Declaration(declaration);
        var line = reference.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
        var path = Path.GetRelativePath(scan.RepoRoot, tree.FilePath)
            .Replace('\\', '/');
        return new PurePolicySourceFact(
            key,
            $"{key} <- {path}:{line}",
            declaration);
    }
}
