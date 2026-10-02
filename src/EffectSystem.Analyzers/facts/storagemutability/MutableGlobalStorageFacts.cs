using System;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.StorageMutability;

/// <summary>グローバル格納可変性の判定</summary>
internal static class MutableGlobalStorageFacts
{
    /// <summary>格納値を変更し得る instance method 名の集合</summary>
    private static readonly ImmutableHashSet<string> MutableGlobalMethods =
        ImmutableHashSet.Create(
            StringComparer.Ordinal,
            "Add", "AddFirst", "AddLast", "AddOrUpdate", "AddRange",
            "Append", "AppendFormat", "AppendJoin", "AppendLine", "Clear",
            "Dequeue", "Enqueue", "EnsureCapacity", "ExceptWith",
            "GetOrAdd", "Insert", "InsertAfter", "InsertBefore",
            "InsertRange", "IntersectWith", "Pop", "Prepend", "Push",
            "Remove", "RemoveAll", "RemoveAt", "RemoveFirst", "RemoveLast",
            "RemoveRange", "RemoveWhere", "Replace", "Reverse", "SetItem",
            "Sort", "SymmetricExceptWith", "TrimExcess", "TryAdd",
            "TryDequeue", "TryPop", "TryRemove", "TryTake", "UnionWith");

    /// <summary>公開後も状態変更できる framework storage 型の分類</summary>
    /// <param name="type">分類する格納型</param>
    /// <returns>既知の可変型なら true</returns>
    [SuppressMessage(
        "Critical Code Smell",
        "S3776",
        Justification = "基線台帳 docs/conformance-baseline.json の S3776-005(複雑さ 19)。名前空間ごとの既知の可変型を一つの分岐列で列挙")]
    internal static bool IsKnownMutableGlobalType(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol ||
            EffectTypeFacts.IsTypeOrBase(type, "System.IO.Stream"))
        {
            return true;
        }

        if (type is not INamedTypeSymbol named)
            return false;

        var original = named.OriginalDefinition;
        var containingNamespace =
            original.ContainingNamespace.ToDisplayString();
        var name = original.Name;
        if (containingNamespace == "System.Collections")
        {
            return name == "ArrayList" ||
                name == "BitArray" ||
                name == "Hashtable" ||
                name == "Queue" ||
                name == "SortedList" ||
                name == "Stack";
        }

        if (containingNamespace == "System.Collections.Generic")
        {
            return name == "Dictionary" ||
                name == "HashSet" ||
                name == "LinkedList" ||
                name == "List" ||
                name == "PriorityQueue" ||
                name == "Queue" ||
                name == "SortedDictionary" ||
                name == "SortedList" ||
                name == "SortedSet" ||
                name == "Stack" ||
                name == "ICollection" ||
                name == "IDictionary" ||
                name == "IList" ||
                name == "ISet";
        }

        if (containingNamespace == "System.Collections.Concurrent")
            return true;

        if (IsImmutableCollectionBuilderType(named))
            return true;

        return (containingNamespace == "System.Text" &&
                name == "StringBuilder") ||
            (containingNamespace == "System.Text.Json" &&
             name == "JsonSerializerOptions") ||
            (containingNamespace == "System.Net.Http" &&
             name == "HttpClient") ||
            (containingNamespace == "System.Diagnostics" &&
             (name == "Process" || name == "Stopwatch")) ||
            (containingNamespace == "System.Threading" &&
             (name == "AsyncLocal" || name == "ThreadLocal")) ||
            (containingNamespace == "System" &&
             (name == "Lazy" || name == "Random"));
    }

    /// <summary>更新 API を持つ immutable collection builder の分類</summary>
    /// <param name="type">分類する named type</param>
    /// <returns>既知の builder 型なら true</returns>
    internal static bool IsImmutableCollectionBuilderType(
        INamedTypeSymbol type)
    {
        if (type.Name != "Builder" ||
            type.ContainingNamespace.ToDisplayString() !=
                "System.Collections.Immutable" ||
            type.ContainingType is not { } containingType)
        {
            return false;
        }

        return containingType.OriginalDefinition.ToDisplayString() is
            "System.Collections.Immutable.ImmutableArray<T>" or
            "System.Collections.Immutable.ImmutableDictionary<TKey, TValue>" or
            "System.Collections.Immutable.ImmutableHashSet<T>" or
            "System.Collections.Immutable.ImmutableList<T>" or
            "System.Collections.Immutable.ImmutableSortedDictionary<TKey, TValue>" or
            "System.Collections.Immutable.ImmutableSortedSet<T>";
    }

    /// <summary>static 格納値を変更する使用位置の識別</summary>
    /// <param name="reference">格納値を指す operation</param>
    /// <returns>参照先の状態を書き換えるなら true</returns>
    internal static bool IsMutableGlobalMutation(IOperation reference)
    {
        IOperation current = reference;
        while (current.Parent is
               IConversionOperation or IParenthesizedOperation)
        {
            current = current.Parent;
        }

        if (current.Parent is IInvocationOperation invocation &&
            ReferenceEquals(invocation.Instance, current) &&
            MutableGlobalMethods.Contains(invocation.TargetMethod.Name))
        {
            return true;
        }

        while (current.Parent is
               IArrayElementReferenceOperation or
               IPropertyReferenceOperation)
        {
            current = current.Parent;
        }

        if (current.Parent is
            ISimpleAssignmentOperation or
            ICompoundAssignmentOperation or
            IIncrementOrDecrementOperation)
        {
            return true;
        }

        return current.Parent is
            IArgumentOperation { Parameter.RefKind: not RefKind.None };
    }
}
