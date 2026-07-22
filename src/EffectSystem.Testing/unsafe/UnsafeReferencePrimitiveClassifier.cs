using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Unsafe;

/// <summary>unsafe symbol 参照 primitive の分類</summary>
internal static class UnsafeReferencePrimitiveClassifier
{
    /// <summary>symbol 参照 primitive の解決</summary>
    /// <param name="symbol">分類する symbol</param>
    /// <param name="symbols">unsafe termination symbols</param>
    /// <returns>違反 primitive 名</returns>
    internal static string? Primitive(
        ISymbol? symbol,
        UnsafeTerminationSymbols symbols) =>
        symbol switch
        {
            IMethodSymbol method =>
                UnsafeMethodPrimitiveClassifier.Primitive(method, symbols),
            IFieldSymbol field
                when SymbolEqualityComparer.Default.Equals(
                         field.ContainingType,
                         symbols.OpCodes) &&
                     field.Name.StartsWith(
                         "Calli",
                         StringComparison.Ordinal) =>
                $"{field.ContainingType.ToDisplayString()}.{field.Name}",
            _ => UnsafeSymbolPrimitiveClassifier.Primitive(symbol, symbols),
        };
}
