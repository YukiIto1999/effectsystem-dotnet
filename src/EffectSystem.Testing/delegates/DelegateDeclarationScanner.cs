using EffectSystem.Testing.Scanning;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EffectSystem.Testing.Delegates;

/// <summary>純粋核の delegate 宣言 scanner</summary>
internal static class DelegateDeclarationScanner
{
    /// <summary>非 Effect 返し delegate 宣言の列挙</summary>
    /// <param name="source">純粋核 source の semantic compilation</param>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <returns>宣言 anchor の重複を除いた安定列</returns>
    internal static IReadOnlyList<DelegateDeclaration> Scan(
        PureCoreSourceCompilation source,
        PureCoreSourceScan scan
    )
    {
        var declarations = new List<DelegateDeclaration>();
        foreach (var tree in source.Trees)
        {
            var model = source.Compilation.GetSemanticModel(tree);
            foreach (var node in tree.GetRoot().DescendantNodes().Where(IsDeclarationNode))
            {
                declarations.AddRange(
                    DeclaredSymbols(node, model)
                        .Select(symbol => CreateDeclaration(symbol, node, tree, scan))
                        .OfType<DelegateDeclaration>()
                );
            }
        }

        return declarations
            .DistinctBy(declaration => declaration.Key)
            .OrderBy(declaration => declaration.Key, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>宣言シンボルからの、許可リストとの照合対象の生成</summary>
    /// <param name="symbol">照合対象へ変換する宣言シンボル</param>
    /// <param name="node">宣言シンボルに対応する構文 node</param>
    /// <param name="tree">宣言シンボルを含む構文木</param>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <returns>検査対象のデリゲートを含む宣言。対象外の場合は <c>null</c></returns>
    private static DelegateDeclaration? CreateDeclaration(
        ISymbol symbol,
        SyntaxNode node,
        SyntaxTree tree,
        PureCoreSourceScan scan
    )
    {
        var namespaceName = symbol.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        if (
            !PureCoreNamespacePolicy.Includes(namespaceName, scan.AdditionalPureNamespaces)
            || DelegateTypeFacts.SymbolType(symbol) is not { } symbolType
        )
        {
            return null;
        }

        var delegates = DelegateTypeFacts.NonEffectDelegates(symbolType).ToArray();
        if (delegates.Length == 0)
            return null;

        var key = DelegateLedgerKey.Create(symbol);
        var relativePath = Path.GetRelativePath(scan.RepoRoot, tree.FilePath).Replace('\\', '/');
        var location =
            symbol.Locations.FirstOrDefault(candidate => candidate.SourceTree == tree)
            ?? node.GetLocation();
        var line = location.GetLineSpan().StartLinePosition.Line + 1;
        return new DelegateDeclaration(
            key,
            $"{key} <- {relativePath}:{line} "
                + $"[{string.Join(", ", delegates.Select(@delegate =>
                @delegate.DelegateInvokeMethod!.ReturnType.ToDisplayString(
                    SymbolDisplayFormat.MinimallyQualifiedFormat)))}]"
        );
    }

    /// <summary>参照先宣言が同じ source 走査で検査済みかの判定</summary>
    /// <param name="symbol">参照先の元宣言</param>
    /// <param name="declarationTrees">source 走査に含まれる構文木</param>
    /// <param name="additionalPureNamespaces">追加する純粋 namespace</param>
    /// <returns>純粋核の走査対象宣言なら true</returns>
    internal static bool Includes(
        ISymbol symbol,
        IReadOnlySet<SyntaxTree> declarationTrees,
        IReadOnlySet<string> additionalPureNamespaces
    ) =>
        PureCoreNamespacePolicy.Includes(
            symbol.ContainingNamespace?.ToDisplayString() ?? string.Empty,
            additionalPureNamespaces
        )
        && symbol.DeclaringSyntaxReferences.Any(reference =>
            declarationTrees.Contains(reference.SyntaxTree)
            && IsDeclarationNode(reference.GetSyntax())
        );

    /// <summary>delegate 宣言面を持つ構文 node の判定</summary>
    /// <param name="node">判定する構文 node</param>
    /// <returns>宣言 scanner の対象 node なら true</returns>
    internal static bool IsDeclarationNode(SyntaxNode node) =>
        (
            node is VariableDeclaratorSyntax variable
            && variable.Parent?.Parent is not EventFieldDeclarationSyntax
        )
        || node
            is EventFieldDeclarationSyntax
                or EventDeclarationSyntax
                or LocalFunctionStatementSyntax
                or MethodDeclarationSyntax
                or DelegateDeclarationSyntax
                or IndexerDeclarationSyntax
                or OperatorDeclarationSyntax
                or ConversionOperatorDeclarationSyntax
                or ParameterSyntax
                or PropertyDeclarationSyntax
                or SingleVariableDesignationSyntax
                or ForEachStatementSyntax;

    /// <summary>構文 node が宣言する全シンボルの列挙</summary>
    /// <param name="node">宣言 scanner の対象 node</param>
    /// <param name="model">node に対応する semantic model</param>
    /// <returns>event field の各変数を展開した宣言シンボル</returns>
    internal static IEnumerable<ISymbol> DeclaredSymbols(SyntaxNode node, SemanticModel model)
    {
        if (node is EventFieldDeclarationSyntax eventField)
        {
            foreach (var variable in eventField.Declaration.Variables)
            {
                if (model.GetDeclaredSymbol(variable) is { } eventSymbol)
                    yield return eventSymbol;
            }

            yield break;
        }

        if (DeclaredSymbol(node, model) is { } symbol)
            yield return symbol;
    }

    /// <summary>構文 node が宣言する単一シンボルの取得</summary>
    /// <param name="node">宣言 scanner の対象 node</param>
    /// <param name="model">node に対応する semantic model</param>
    /// <returns>node に対応する宣言シンボルまたは null</returns>
    private static ISymbol? DeclaredSymbol(SyntaxNode node, SemanticModel model) =>
        node switch
        {
            VariableDeclaratorSyntax declaration => model.GetDeclaredSymbol(declaration),
            EventDeclarationSyntax declaration => model.GetDeclaredSymbol(declaration),
            LocalFunctionStatementSyntax declaration => model.GetDeclaredSymbol(declaration),
            MethodDeclarationSyntax declaration => model.GetDeclaredSymbol(declaration),
            DelegateDeclarationSyntax declaration => model.GetDeclaredSymbol(declaration),
            IndexerDeclarationSyntax declaration => model.GetDeclaredSymbol(declaration),
            OperatorDeclarationSyntax declaration => model.GetDeclaredSymbol(declaration),
            ConversionOperatorDeclarationSyntax declaration => model.GetDeclaredSymbol(declaration),
            ParameterSyntax declaration => model.GetDeclaredSymbol(declaration),
            PropertyDeclarationSyntax declaration => model.GetDeclaredSymbol(declaration),
            SingleVariableDesignationSyntax declaration => model.GetDeclaredSymbol(declaration),
            ForEachStatementSyntax declaration => model.GetDeclaredSymbol(declaration),
            _ => null,
        };
}
