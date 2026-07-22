using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Unsafe;

/// <summary>unsafe 終端に属する symbol type の判定</summary>
internal static class UnsafeSymbolPrimitiveClassifier
{
    /// <summary>symbol が公開する型からの unsafe primitive 解決</summary>
    /// <param name="symbol">判定する参照先 symbol</param>
    /// <param name="symbols">unsafe termination symbols</param>
    /// <returns>symbol type に含まれる unsafe primitive または null</returns>
    internal static string? Primitive(
        ISymbol? symbol,
        UnsafeTerminationSymbols symbols)
    {
        var type = symbol switch
        {
            IAliasSymbol { Target: ITypeSymbol target } => target,
            IEventSymbol @event => @event.Type,
            IFieldSymbol field => field.Type,
            ILocalSymbol local => local.Type,
            IMethodSymbol method => method.ReturnType,
            INamedTypeSymbol namedType => namedType,
            IParameterSymbol parameter => parameter.Type,
            IPropertySymbol property => property.Type,
            _ => symbol?.ContainingType,
        };
        return UnsafeTypePrimitiveClassifier.Primitive(type, symbols)
            ?? UnsafeTypePrimitiveClassifier.Primitive(symbol?.ContainingType, symbols);
    }
}
