using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.StorageMutability;

/// <summary>グローバル格納可変性の判定</summary>
internal static class MutableGlobalStorageFacts
{
    /// <summary>格納値を変更し得る instance method 名の集合</summary>
    private static readonly ImmutableHashSet<string> MutableGlobalMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Add",
        "AddFirst",
        "AddLast",
        "AddOrUpdate",
        "AddRange",
        "Append",
        "AppendFormat",
        "AppendJoin",
        "AppendLine",
        "Clear",
        "Dequeue",
        "Enqueue",
        "EnsureCapacity",
        "ExceptWith",
        "GetOrAdd",
        "Insert",
        "InsertAfter",
        "InsertBefore",
        "InsertRange",
        "IntersectWith",
        "Pop",
        "Prepend",
        "Push",
        "Remove",
        "RemoveAll",
        "RemoveAt",
        "RemoveFirst",
        "RemoveLast",
        "RemoveRange",
        "RemoveWhere",
        "Replace",
        "Reverse",
        "SetItem",
        "Sort",
        "SymmetricExceptWith",
        "TrimExcess",
        "TryAdd",
        "TryDequeue",
        "TryPop",
        "TryRemove",
        "TryTake",
        "UnionWith"
    );

    /// <summary>名前空間ごとの公開後も状態変更できる framework 型名の集合</summary>
    private static readonly ImmutableDictionary<
        string,
        ImmutableHashSet<string>
    > MutableTypeNamesByNamespace =
        // 型引数は推論に任せない。変異で引数が `c ? [] : [...]` になると推論できず compile が落ちる
        ImmutableDictionary.CreateRange<string, ImmutableHashSet<string>>(
            StringComparer.Ordinal,
            [
                TypeNames(
                    "System.Collections",
                    "ArrayList",
                    "BitArray",
                    "Hashtable",
                    "Queue",
                    "SortedList",
                    "Stack"
                ),
                TypeNames(
                    "System.Collections.Generic",
                    "Dictionary",
                    "HashSet",
                    "LinkedList",
                    "List",
                    "PriorityQueue",
                    "Queue",
                    "SortedDictionary",
                    "SortedList",
                    "SortedSet",
                    "Stack",
                    "ICollection",
                    "IDictionary",
                    "IList",
                    "ISet"
                ),
                TypeNames("System.Text", "StringBuilder"),
                TypeNames("System.Text.Json", "JsonSerializerOptions"),
                TypeNames("System.Net.Http", "HttpClient"),
                TypeNames("System.Diagnostics", "Process", "Stopwatch"),
                TypeNames("System.Threading", "AsyncLocal", "ThreadLocal"),
                TypeNames("System", "Lazy", "Random"),
            ]
        );

    /// <summary>公開後も状態変更できる framework storage 型の分類</summary>
    /// <param name="type">分類する格納型</param>
    /// <returns>既知の可変型なら true</returns>
    internal static bool IsKnownMutableGlobalType(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol || EffectTypeFacts.IsTypeOrBase(type, "System.IO.Stream"))
        {
            return true;
        }

        if (type is not INamedTypeSymbol named)
            return false;

        var original = named.OriginalDefinition;
        var containingNamespace = original.ContainingNamespace.ToDisplayString();
        if (
            containingNamespace == "System.Collections.Concurrent"
            || IsImmutableCollectionBuilderType(named)
        )
        {
            return true;
        }

        return MutableTypeNamesByNamespace.TryGetValue(containingNamespace, out var names)
            && names.Contains(original.Name);
    }

    /// <summary>名前空間と型名の集合の組の構築</summary>
    /// <param name="containingNamespace">型を含む名前空間</param>
    /// <param name="names">名前空間の中の型名</param>
    /// <returns>名前空間から型名の集合への組</returns>
    private static KeyValuePair<string, ImmutableHashSet<string>> TypeNames(
        string containingNamespace,
        params string[] names
    ) => new(containingNamespace, ImmutableHashSet.Create(StringComparer.Ordinal, names));

    /// <summary>更新 API を持つ immutable collection builder の分類</summary>
    /// <param name="type">分類する named type</param>
    /// <returns>既知の builder 型なら true</returns>
    internal static bool IsImmutableCollectionBuilderType(INamedTypeSymbol type)
    {
        if (
            type.Name != "Builder"
            || type.ContainingNamespace.ToDisplayString() != "System.Collections.Immutable"
            || type.ContainingType is not { } containingType
        )
        {
            return false;
        }

        return containingType.OriginalDefinition.ToDisplayString()
            is "System.Collections.Immutable.ImmutableArray<T>"
                or "System.Collections.Immutable.ImmutableDictionary<TKey, TValue>"
                or "System.Collections.Immutable.ImmutableHashSet<T>"
                or "System.Collections.Immutable.ImmutableList<T>"
                or "System.Collections.Immutable.ImmutableSortedDictionary<TKey, TValue>"
                or "System.Collections.Immutable.ImmutableSortedSet<T>";
    }

    /// <summary>static 格納値を変更する使用位置の識別</summary>
    /// <param name="reference">格納値を指す operation</param>
    /// <returns>参照先の状態を書き換えるなら true</returns>
    internal static bool IsMutableGlobalMutation(IOperation reference)
    {
        IOperation current = reference;
        while (current.Parent is IConversionOperation or IParenthesizedOperation)
        {
            current = current.Parent;
        }

        if (
            current.Parent is IInvocationOperation invocation
            && ReferenceEquals(invocation.Instance, current)
            && MutableGlobalMethods.Contains(invocation.TargetMethod.Name)
        )
        {
            return true;
        }

        while (current.Parent is IArrayElementReferenceOperation or IPropertyReferenceOperation)
        {
            current = current.Parent;
        }

        if (
            current.Parent
            is ISimpleAssignmentOperation
                or ICompoundAssignmentOperation
                or IIncrementOrDecrementOperation
        )
        {
            return true;
        }

        return current.Parent is IArgumentOperation { Parameter.RefKind: not RefKind.None };
    }
}
