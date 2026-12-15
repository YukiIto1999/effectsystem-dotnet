using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Delegates;

/// <summary>delegate seam の型判定</summary>
internal static class DelegateTypeFacts
{
    /// <summary>Effect 型を所有する namespace</summary>
    private const string EffectNamespace = "EffectSystem.Domain";

    /// <summary>宣言シンボルが公開する型の取得</summary>
    /// <param name="symbol">型を取得する宣言シンボル</param>
    /// <returns>宣言面に現れる型または null</returns>
    internal static ITypeSymbol? SymbolType(ISymbol symbol) =>
        symbol switch
        {
            IFieldSymbol field => field.Type,
            ILocalSymbol local => local.Type,
            IEventSymbol @event => @event.Type,
            IMethodSymbol method => method.ReturnType,
            INamedTypeSymbol { TypeKind: TypeKind.Delegate } type => type,
            IParameterSymbol parameter => parameter.Type,
            IPropertySymbol property => property.Type,
            _ => null,
        };

    /// <summary>入れ子型から非 Effect 返し delegate を再帰列挙</summary>
    /// <param name="type">検査する宣言型</param>
    /// <returns>型引数と配列要素に含まれる非 Effect 返し delegate</returns>
    internal static IEnumerable<INamedTypeSymbol> NonEffectDelegates(ITypeSymbol type)
    {
        if (
            type is INamedTypeSymbol
            {
                TypeKind: TypeKind.Delegate,
                DelegateInvokeMethod: { } invoke,
            } @delegate
        )
        {
            if (!ReturnsEffect(invoke.ReturnType))
                yield return @delegate;
            yield break;
        }

        if (type is IArrayTypeSymbol array)
        {
            foreach (var nested in NonEffectDelegates(array.ElementType))
                yield return nested;
            yield break;
        }

        if (type is not INamedTypeSymbol named)
            yield break;

        foreach (var argument in named.TypeArguments)
        {
            foreach (var nested in NonEffectDelegates(argument))
                yield return nested;
        }
    }

    /// <summary>入れ子型から値返し delegate を再帰列挙</summary>
    /// <param name="type">検査する宣言型</param>
    /// <returns>void と非同期と Effect を除く値返し delegate</returns>
    internal static IEnumerable<INamedTypeSymbol> ValueReturningDelegates(ITypeSymbol type) =>
        NonEffectDelegates(type)
            .Where(@delegate => IsValueReturning(@delegate.DelegateInvokeMethod!.ReturnType));

    /// <summary>Effect 戻り値型の厳密判定</summary>
    /// <param name="returnType">delegate または method の戻り値型</param>
    /// <returns>EffectSystem.Domain.Effect の arity 3 なら true</returns>
    internal static bool ReturnsEffect(ITypeSymbol returnType) =>
        returnType is INamedTypeSymbol { Arity: 3 } named
        && named.OriginalDefinition.Name == "Effect"
        && named.OriginalDefinition.ContainingType is null
        && named.OriginalDefinition.ContainingNamespace.ToDisplayString() == EffectNamespace;

    /// <summary>走査外 method group の値返し判定</summary>
    /// <param name="returnType">参照先 method の戻り値型</param>
    /// <returns>void と非同期と Effect を除く戻り値なら true</returns>
    internal static bool IsValueReturning(ITypeSymbol returnType)
    {
        if (ReturnsEffect(returnType) || returnType.SpecialType == SpecialType.System_Void)
            return false;

        return returnType is not INamedTypeSymbol named || !IsFrameworkAsyncType(named);
    }

    /// <summary>framework 非同期戻り値型の判定</summary>
    /// <param name="type">判定する named type</param>
    /// <returns>top-level の Task または ValueTask なら true</returns>
    private static bool IsFrameworkAsyncType(INamedTypeSymbol type)
    {
        var definition = type.OriginalDefinition;
        return definition.ContainingType is null
            && definition.ContainingNamespace.ToDisplayString() == "System.Threading.Tasks"
            && definition.Name is "Task" or "ValueTask"
            && definition.Arity is 0 or 1;
    }
}
