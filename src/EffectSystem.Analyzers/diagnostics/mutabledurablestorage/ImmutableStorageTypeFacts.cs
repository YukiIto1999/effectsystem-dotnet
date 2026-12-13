using System.Collections.Generic;
using System.Linq;
using EffectSystem.Analyzers.Facts;
using EffectSystem.Analyzers.Facts.StorageMutability;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Diagnostics.MutableDurableStorage;

/// <summary>永続格納型の再帰的不変性判定</summary>
internal static class ImmutableStorageTypeFacts
{
    /// <summary>永続共有に適する再帰的不変型の識別</summary>
    /// <param name="type">不変性を調べる型</param>
    /// <returns>公開後の instance 状態が変化しない型なら true</returns>
    internal static bool IsImmutableInstanceFieldType(ITypeSymbol type) =>
        IsImmutableInstanceFieldType(
            type,
            new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default)
        );

    /// <summary>循環を余帰納的に扱う格納型の不変性検査</summary>
    /// <param name="type">現在の検査対象型</param>
    /// <param name="visited">探索中の型の集合</param>
    /// <returns>公開後の instance 状態が変化しない型なら true</returns>
    internal static bool IsImmutableInstanceFieldType(
        ITypeSymbol type,
        HashSet<ITypeSymbol> visited
    )
    {
        if (type.TypeKind is TypeKind.Enum or TypeKind.Delegate)
            return true;

        if (IsImmutableSpecialType(type.SpecialType))
            return true;

        if (MutableGlobalStorageFacts.IsKnownMutableGlobalType(type))
            return false;

        // 再帰循環は余帰納的に不変と仮定する
        if (visited.Contains(type))
            return true;

        if (type is not INamedTypeSymbol named)
            return false;

        visited.Add(type);
        try
        {
            return IsImmutableNamedType(named, visited);
        }
        finally
        {
            visited.Remove(type);
        }
    }

    /// <summary>値の変化しない組み込み型の分類</summary>
    /// <param name="specialType">分類する組み込み型の種類</param>
    /// <returns>不変な組み込み型なら true</returns>
    private static bool IsImmutableSpecialType(SpecialType specialType) =>
        specialType
            is SpecialType.System_Boolean
                or SpecialType.System_Byte
                or SpecialType.System_Char
                or SpecialType.System_Decimal
                or SpecialType.System_Double
                or SpecialType.System_Int16
                or SpecialType.System_Int32
                or SpecialType.System_Int64
                or SpecialType.System_SByte
                or SpecialType.System_Single
                or SpecialType.System_String
                or SpecialType.System_UInt16
                or SpecialType.System_UInt32
                or SpecialType.System_UInt64;

    /// <summary>探索中の集合に加えた named type の不変性検査</summary>
    /// <param name="named">不変性を調べる named type</param>
    /// <param name="visited">探索中の型の集合</param>
    /// <returns>公開後の instance 状態が変化しない型なら true</returns>
    private static bool IsImmutableNamedType(INamedTypeSymbol named, HashSet<ITypeSymbol> visited)
    {
        if (IsKnownImmutableFrameworkType(named))
            return true;

        if (named.OriginalDefinition.ToDisplayString() == "System.Nullable<T>")
            return IsImmutableInstanceFieldType(named.TypeArguments[0], visited);

        if (IsImmutableCollectionType(named))
        {
            return named.TypeArguments.All(argument =>
                IsImmutableInstanceFieldType(argument, visited)
            );
        }

        if (named.IsValueType)
            return named.IsReadOnly && HasImmutableInstanceStorage(named, visited);

        return named.TypeKind == TypeKind.Class
            && (named.IsSealed || IsClosedType(named))
            && HasImmutableInstanceStorage(named, visited);
    }

    /// <summary>閉じた型を表す属性の検出</summary>
    /// <param name="type">属性を調べる型</param>
    /// <returns>閉じた型の属性を持つ型なら true</returns>
    internal static bool IsClosedType(INamedTypeSymbol type) =>
        type.GetAttributes()
            .Any(attribute =>
                attribute.AttributeClass?.ToDisplayString()
                == StorageMutabilityFacts.ClosedAttributeMetadataName
            );

    /// <summary>状態を公開後に変更しない framework 型の分類</summary>
    /// <param name="type">分類する framework 型</param>
    /// <returns>既知の不変型なら true</returns>
    internal static bool IsKnownImmutableFrameworkType(INamedTypeSymbol type) =>
        type.OriginalDefinition.ToDisplayString()
            is "System.DateTime"
                or "System.Guid"
                or "System.Uri"
                or "System.Version";

    /// <summary>基底型を含む instance storage の不変性検査</summary>
    /// <param name="type">格納構造を調べる型</param>
    /// <param name="visited">探索中の型の集合</param>
    /// <returns>全 instance 格納が不変なら true</returns>
    internal static bool HasImmutableInstanceStorage(
        INamedTypeSymbol type,
        HashSet<ITypeSymbol> visited
    )
    {
        for (
            var current = type;
            current is not null && current.SpecialType != SpecialType.System_Object;
            current = current.BaseType
        )
        {
            if (
                !current
                    .GetMembers()
                    .OfType<IFieldSymbol>()
                    .Where(field => !field.IsStatic)
                    .All(field => HasImmutableFieldStorage(field, visited))
            )
                return false;
        }

        return true;
    }

    /// <summary>field 単位での格納不変性の検査</summary>
    /// <param name="field">検査する instance field</param>
    /// <param name="visited">探索中の型の集合</param>
    /// <returns>再代入不能な不変値格納なら true</returns>
    private static bool HasImmutableFieldStorage(IFieldSymbol field, HashSet<ITypeSymbol> visited)
    {
        if (field.AssociatedSymbol is IPropertySymbol property)
            return HasImmutablePropertyStorage(property, visited);

        return field.IsReadOnly && IsImmutableInstanceFieldType(field.Type, visited);
    }

    /// <summary>property backing field の格納不変性の検査</summary>
    /// <param name="property">検査する property</param>
    /// <param name="visited">探索中の型の集合</param>
    /// <returns>設定経路を制限した不変値格納なら true</returns>
    private static bool HasImmutablePropertyStorage(
        IPropertySymbol property,
        HashSet<ITypeSymbol> visited
    ) =>
        (property.SetMethod is null || property.SetMethod.IsInitOnly)
        && IsImmutableInstanceFieldType(property.Type, visited);

    /// <summary>要素型を固定する immutable collection の分類</summary>
    /// <param name="type">分類する named type</param>
    /// <returns>既知の immutable collection 型なら true</returns>
    internal static bool IsImmutableCollectionType(INamedTypeSymbol type) =>
        type.OriginalDefinition.ToDisplayString()
            is "System.Collections.Immutable.IImmutableDictionary<TKey, TValue>"
                or "System.Collections.Immutable.IImmutableList<T>"
                or "System.Collections.Immutable.IImmutableQueue<T>"
                or "System.Collections.Immutable.IImmutableSet<T>"
                or "System.Collections.Immutable.IImmutableStack<T>"
                or "System.Collections.Immutable.ImmutableArray<T>"
                or "System.Collections.Immutable.ImmutableDictionary<TKey, TValue>"
                or "System.Collections.Immutable.ImmutableHashSet<T>"
                or "System.Collections.Immutable.ImmutableList<T>"
                or "System.Collections.Immutable.ImmutableQueue<T>"
                or "System.Collections.Immutable.ImmutableSortedDictionary<TKey, TValue>"
                or "System.Collections.Immutable.ImmutableSortedSet<T>"
                or "System.Collections.Immutable.ImmutableStack<T>"
                or "System.Collections.Frozen.FrozenDictionary<TKey, TValue>"
                or "System.Collections.Frozen.FrozenSet<T>";
}
