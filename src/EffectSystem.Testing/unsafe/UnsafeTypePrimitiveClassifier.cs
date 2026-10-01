using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Unsafe;

/// <summary>unsafe 終端に属する型 primitive の再帰判定</summary>
internal static class UnsafeTypePrimitiveClassifier
{
    /// <summary>型からの unsafe primitive 解決</summary>
    /// <param name="type">判定する型</param>
    /// <param name="symbols">unsafe termination symbols</param>
    /// <returns>最初に到達した unsafe primitive または null</returns>
    internal static string? Primitive(
        ITypeSymbol? type,
        UnsafeTerminationSymbols symbols) =>
        Primitive(
            type,
            symbols,
            new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    /// <summary>訪問済み集合を用いる unsafe primitive 解決</summary>
    /// <param name="type">判定する型</param>
    /// <param name="symbols">unsafe termination symbols</param>
    /// <param name="visited">再帰済み型の集合</param>
    /// <returns>最初に到達した unsafe primitive または null</returns>
    [SuppressMessage(
        "Critical Code Smell",
        "S3776",
        Justification = "基線台帳 docs/conformance-baseline.json の S3776-006(複雑さ 24)。配列・型引数・基底・interface・外側の型を一つの再帰で探索")]
    private static string? Primitive(
        ITypeSymbol? type,
        UnsafeTerminationSymbols symbols,
        ISet<ITypeSymbol> visited)
    {
        if (type is null || !visited.Add(type))
            return null;
        if (type is IFunctionPointerTypeSymbol)
            return "delegate*";
        if (type is IPointerTypeSymbol)
            return "pointer";
        if (type is IArrayTypeSymbol array)
            return Primitive(array.ElementType, symbols, visited);

        if (type is ITypeParameterSymbol typeParameter)
        {
            foreach (var constraint in typeParameter.ConstraintTypes)
            {
                var constraintPrimitive = Primitive(constraint, symbols, visited);
                if (constraintPrimitive is not null)
                    return constraintPrimitive;
            }

            return null;
        }

        if (type is not INamedTypeSymbol namedType)
            return null;

        var original = namedType.OriginalDefinition;
        if (original.ContainingNamespace.ToDisplayString() ==
            "System.Runtime.InteropServices")
        {
            return original.ToDisplayString();
        }

        if (SymbolEqualityComparer.Default.Equals(original, symbols.Unsafe) ||
            SymbolEqualityComparer.Default.Equals(original, symbols.RuntimeHelpers) ||
            SymbolEqualityComparer.Default.Equals(original, symbols.TypedReference) ||
            SymbolEqualityComparer.Default.Equals(original, symbols.ArgIterator) ||
            SymbolEqualityComparer.Default.Equals(original, symbols.RuntimeArgumentHandle))
        {
            return original.ToDisplayString();
        }

        var baseTypePrimitive = Primitive(namedType.BaseType, symbols, visited);
        if (baseTypePrimitive is not null)
            return baseTypePrimitive;

        foreach (var implementedInterface in namedType.AllInterfaces)
        {
            var interfacePrimitive = Primitive(implementedInterface, symbols, visited);
            if (interfacePrimitive is not null)
                return interfacePrimitive;
        }

        var containingTypePrimitive = Primitive(namedType.ContainingType, symbols, visited);
        if (containingTypePrimitive is not null)
            return containingTypePrimitive;

        foreach (var typeArgument in namedType.TypeArguments)
        {
            var argumentPrimitive = Primitive(typeArgument, symbols, visited);
            if (argumentPrimitive is not null)
                return argumentPrimitive;
        }

        return null;
    }
}
