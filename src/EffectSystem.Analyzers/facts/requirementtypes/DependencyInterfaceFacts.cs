using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;

namespace EffectSystem.Analyzers.Facts.RequirementTypes;

/// <summary>依存 interface 型の分類 facts</summary>
internal static class DependencyInterfaceFacts
{
    /// <summary>依存 interface の判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns>依存 interface を含む型なら true</returns>
    internal static bool IsDependencyInterface(ITypeSymbol type)
    {
        if (type.ToDisplayString() == EffectRequirementsMetadataName)
            return false;

        if (type is ITypeParameterSymbol parameter)
        {
            return parameter.ConstraintTypes.Any(IsDependencyInterface);
        }

        if (type is not INamedTypeSymbol
            {
                TypeKind: TypeKind.Interface,
            } named)
        {
            return false;
        }

        if (IsFrameworkValueInterface(named))
            return false;

        var original = named.OriginalDefinition;
        var containingNamespace =
            original.ContainingNamespace.ToDisplayString();
        var name = original.Name;
        if (containingNamespace is
                "System.Collections" or "System.Collections.Generic" &&
            name is
                "ICollection" or
                "IDictionary" or
                "IEnumerable" or
                "IList" or
                "IReadOnlyCollection" or
                "IReadOnlyDictionary" or
                "IReadOnlyList" or
                "IReadOnlySet" or
                "ISet")
        {
            return ContainsDependencyInterface(named.TypeArguments);
        }

        if (containingNamespace == "System.Collections.Immutable" &&
            name is
                "IImmutableDictionary" or
                "IImmutableList" or
                "IImmutableQueue" or
                "IImmutableSet" or
                "IImmutableStack")
        {
            return ContainsDependencyInterface(named.TypeArguments);
        }

        if (containingNamespace == "System.Linq" &&
            name is "IGrouping" or "ILookup")
        {
            return ContainsDependencyInterface(named.TypeArguments);
        }

        return true;
    }

    /// <summary>framework 値 interface の判定</summary>
    /// <param name="type">判定する interface 型</param>
    /// <returns>framework 値 interface なら true</returns>
    internal static bool IsFrameworkValueInterface(INamedTypeSymbol type)
    {
        var original = type.OriginalDefinition;
        if (original.ContainingNamespace.ToDisplayString() != "System")
            return false;

        return original.MetadataName is
            "IComparable" or
            "IComparable`1" or
            "IConvertible" or
            "IEquatable`1" or
            "IFormattable" or
            "IFormatProvider" or
            "ISpanFormattable" or
            "IUtf8SpanFormattable";
    }

    /// <summary>依存 interface 型引数の判定</summary>
    /// <param name="typeArguments">判定する型引数</param>
    /// <returns>依存 interface を含むなら true</returns>
    internal static bool ContainsDependencyInterface(
        ImmutableArray<ITypeSymbol> typeArguments)
    {
        return typeArguments.Any(IsDependencyInterface);
    }
}
