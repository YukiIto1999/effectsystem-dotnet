using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using EffectSystem.Testing.Delegates;
using EffectSystem.Testing.Scanning;

namespace EffectSystem.Testing.Policies;

/// <summary>純粋核の policy と comparer 宣言 scanner</summary>
internal static class PurePolicyDeclarationScanner
{
    internal static IReadOnlyList<PurePolicySourceFact> Scan(
        PureCoreSourceCompilation source,
        PureCoreSourceScan scan)
    {
        var policies = new SourcePurePolicyFacts(source.Compilation);
        var declarations = new List<PurePolicySourceFact>();
        foreach (var tree in source.Trees)
        {
            var model = source.Compilation.GetSemanticModel(tree);
            foreach (var node in tree.GetRoot().DescendantNodes()
                         .Where(DelegateDeclarationScanner.IsDeclarationNode))
            {
                declarations.AddRange(
                    DelegateDeclarationScanner.DeclaredSymbols(node, model)
                        .Select(symbol => Create(
                            symbol,
                            tree,
                            scan,
                            policies))
                        .OfType<PurePolicySourceFact>());
            }

            declarations.AddRange(
                tree.GetRoot().DescendantNodes()
                    .OfType<TypeDeclarationSyntax>()
                    .Select(node => model.GetDeclaredSymbol(node))
                    .OfType<INamedTypeSymbol>()
                    .Select(symbol => Create(
                        symbol,
                        tree,
                        scan,
                        policies))
                    .OfType<PurePolicySourceFact>());
        }

        return declarations
            .DistinctBy(
                declaration => declaration.Symbol,
                SymbolEqualityComparer.Default)
            .OrderBy(declaration => declaration.Key, StringComparer.Ordinal)
            .ToArray();
    }

    private static PurePolicySourceFact? Create(
        ISymbol symbol,
        SyntaxTree tree,
        PureCoreSourceScan scan,
        SourcePurePolicyFacts policies)
    {
        var namespaceName =
            symbol.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        var type = symbol is INamedTypeSymbol named &&
            policies.IsPolicyProvider(named)
                ? named
                : DelegateTypeFacts.SymbolType(symbol);
        if (!PureCoreNamespacePolicy.Includes(
                namespaceName,
                scan.AdditionalPureNamespaces) ||
            type is null ||
            !policies.ContainsPurePolicy(type))
        {
            return null;
        }

        var key = PurePolicyLedgerKey.Declaration(symbol);
        var location = symbol.Locations.FirstOrDefault(candidate =>
            candidate.SourceTree == tree);
        var line = (location ?? symbol.Locations[0])
            .GetLineSpan().StartLinePosition.Line + 1;
        var path = Path.GetRelativePath(scan.RepoRoot, tree.FilePath)
            .Replace('\\', '/');
        return new PurePolicySourceFact(
            key,
            $"{key} <- {path}:{line} [{type.ToDisplayString()}]",
            symbol);
    }
}
