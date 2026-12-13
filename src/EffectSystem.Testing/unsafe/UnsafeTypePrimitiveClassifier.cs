using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Unsafe;

/// <summary>unsafe 終端に属する型 primitive の再帰判定</summary>
internal static class UnsafeTypePrimitiveClassifier
{
    /// <summary>型からの unsafe primitive 解決</summary>
    /// <param name="type">判定する型</param>
    /// <param name="symbols">unsafe termination symbols</param>
    /// <returns>最初に到達した unsafe primitive または null</returns>
    internal static string? Primitive(ITypeSymbol? type, UnsafeTerminationSymbols symbols) =>
        Primitive(type, symbols, new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    /// <summary>訪問済み集合を用いる unsafe primitive 解決</summary>
    /// <param name="type">判定する型</param>
    /// <param name="symbols">unsafe termination symbols</param>
    /// <param name="visited">再帰済み型の集合</param>
    /// <returns>最初に到達した unsafe primitive または null</returns>
    private static string? Primitive(
        ITypeSymbol? type,
        UnsafeTerminationSymbols symbols,
        ISet<ITypeSymbol> visited
    )
    {
        if (type is null || !visited.Add(type))
            return null;

        return type switch
        {
            IFunctionPointerTypeSymbol => "delegate*",
            IPointerTypeSymbol => "pointer",
            IArrayTypeSymbol array => Primitive(array.ElementType, symbols, visited),
            ITypeParameterSymbol typeParameter => FirstPrimitive(
                typeParameter.ConstraintTypes,
                symbols,
                visited
            ),
            INamedTypeSymbol namedType => NamedPrimitive(namedType, symbols, visited),
            _ => null,
        };
    }

    /// <summary>named type からの unsafe primitive 解決</summary>
    /// <param name="namedType">判定する named type</param>
    /// <param name="symbols">unsafe termination symbols</param>
    /// <param name="visited">再帰済み型の集合</param>
    /// <returns>最初に到達した unsafe primitive または null</returns>
    private static string? NamedPrimitive(
        INamedTypeSymbol namedType,
        UnsafeTerminationSymbols symbols,
        ISet<ITypeSymbol> visited
    )
    {
        var original = namedType.OriginalDefinition;
        if (
            original.ContainingNamespace.ToDisplayString() == "System.Runtime.InteropServices"
            || IsTerminationType(original, symbols)
        )
        {
            return original.ToDisplayString();
        }

        return FirstPrimitive(RelatedTypes(namedType), symbols, visited);
    }

    /// <summary>unsafe 終端そのものである型の判定</summary>
    /// <param name="original">判定する型の元の定義</param>
    /// <param name="symbols">unsafe termination symbols</param>
    /// <returns>unsafe 終端の型なら true</returns>
    private static bool IsTerminationType(
        INamedTypeSymbol original,
        UnsafeTerminationSymbols symbols
    ) =>
        SymbolEqualityComparer.Default.Equals(original, symbols.Unsafe)
        || SymbolEqualityComparer.Default.Equals(original, symbols.RuntimeHelpers)
        || SymbolEqualityComparer.Default.Equals(original, symbols.TypedReference)
        || SymbolEqualityComparer.Default.Equals(original, symbols.ArgIterator)
        || SymbolEqualityComparer.Default.Equals(original, symbols.RuntimeArgumentHandle);

    /// <summary>探索の順に並べた基底・interface・外側の型・型引数</summary>
    /// <param name="namedType">探索元の named type</param>
    /// <returns>探索の順の関連型</returns>
    private static IEnumerable<ITypeSymbol?> RelatedTypes(INamedTypeSymbol namedType)
    {
        yield return namedType.BaseType;
        foreach (var implementedInterface in namedType.AllInterfaces)
            yield return implementedInterface;
        yield return namedType.ContainingType;
        foreach (var typeArgument in namedType.TypeArguments)
            yield return typeArgument;
    }

    /// <summary>型の列から最初に到達した unsafe primitive の解決</summary>
    /// <param name="types">順に判定する型</param>
    /// <param name="symbols">unsafe termination symbols</param>
    /// <param name="visited">再帰済み型の集合</param>
    /// <returns>最初に到達した unsafe primitive または null</returns>
    private static string? FirstPrimitive(
        IEnumerable<ITypeSymbol?> types,
        UnsafeTerminationSymbols symbols,
        ISet<ITypeSymbol> visited
    )
    {
        foreach (var type in types)
        {
            var primitive = Primitive(type, symbols, visited);
            if (primitive is not null)
                return primitive;
        }

        return null;
    }
}
