using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Delegates;

/// <summary>delegate 台帳 key の symbol 同一性</summary>
internal static class DelegateLedgerKey
{
    /// <summary>宣言 symbol の台帳 key 生成</summary>
    /// <param name="symbol">key 化する宣言 symbol</param>
    /// <returns><c>Kind::ContainingType::Member`Arity(ParameterCount)[::Name]</c> 形式の key</returns>
    internal static string Create(ISymbol symbol)
    {
        var member = symbol is ILocalSymbol or IParameterSymbol
            ? symbol.ContainingSymbol
            : symbol;
        var container = member.ContainingType is { } containingType
            ? MetadataFullName(containingType)
            : NamespaceName(member.ContainingNamespace);
        var memberName = member.MetadataName;
        if (member is IMethodSymbol method)
            memberName += $"`{method.Arity}({method.Parameters.Length})";
        var declarationName = SymbolEqualityComparer.Default.Equals(symbol, member)
            ? string.Empty
            : $"::{symbol.MetadataName}";
        return $"{symbol.Kind}::{container}::{memberName}{declarationName}";
    }

    /// <summary>包含型の metadata 完全名生成</summary>
    /// <param name="type">完全名を生成する包含型</param>
    /// <returns>CLR canonical 形式の metadata 完全名</returns>
    private static string MetadataFullName(INamedTypeSymbol type)
    {
        var names = new Stack<string>();
        for (INamedTypeSymbol? current = type.OriginalDefinition;
             current is not null;
             current = current.ContainingType?.OriginalDefinition)
        {
            names.Push(current.MetadataName);
        }

        var namespaceName = NamespaceName(type.ContainingNamespace);
        var typeName = string.Join("+", names);
        return namespaceName.Length == 0 ? typeName : $"{namespaceName}.{typeName}";
    }

    /// <summary>metadata 完全名へ使う namespace 名生成</summary>
    /// <param name="namespaceSymbol">完全名を生成する namespace symbol</param>
    /// <returns>global namespace なら空文字列</returns>
    private static string NamespaceName(INamespaceSymbol? namespaceSymbol) =>
        namespaceSymbol is null || namespaceSymbol.IsGlobalNamespace
            ? string.Empty
            : namespaceSymbol.ToDisplayString();
}
