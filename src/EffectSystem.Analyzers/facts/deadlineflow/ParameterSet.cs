using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>個数に上限を設けない引数 symbol の不変集合</summary>
internal sealed class ParameterSet : IEquatable<ParameterSet>
{
    /// <summary>元の定義へ正規化した引数 symbol の集合</summary>
    private readonly ImmutableHashSet<IParameterSymbol> _items;

    /// <summary>集合の構築</summary>
    /// <param name="items">元の定義へ正規化した引数 symbol の集合</param>
    private ParameterSet(ImmutableHashSet<IParameterSymbol> items) => _items = items;

    /// <summary>引数を含まない集合</summary>
    /// <value>空の集合</value>
    internal static ParameterSet Empty { get; } =
        new(ImmutableHashSet.Create<IParameterSymbol>(SymbolEqualityComparer.Default));

    /// <summary>集合の要素数</summary>
    /// <value>含まれる引数の個数</value>
    internal int Count => _items.Count;

    /// <summary>集合の全要素</summary>
    /// <value>含まれる引数 symbol</value>
    internal IEnumerable<IParameterSymbol> Items => _items;

    /// <summary>引数が集合に含まれるかの判定</summary>
    /// <param name="parameter">判定する引数</param>
    /// <returns>元の定義が一致する引数を含む場合に true</returns>
    internal bool Contains(IParameterSymbol parameter) => _items.Contains(Normalize(parameter));

    /// <summary>引数を加えた集合の作成</summary>
    /// <param name="parameter">加える引数</param>
    /// <returns>既に含む場合は同じ集合となる引数を含む集合</returns>
    internal ParameterSet Add(IParameterSymbol parameter)
    {
        var added = _items.Add(Normalize(parameter));
        return ReferenceEquals(added, _items) ? this : new ParameterSet(added);
    }

    /// <summary>二つの集合の和集合の作成</summary>
    /// <param name="other">合成する集合</param>
    /// <returns>増えない場合は同じ集合となるどちらかに含まれる引数の集合</returns>
    internal ParameterSet Union(ParameterSet other)
    {
        if (other._items.IsEmpty)
            return this;

        if (_items.IsEmpty)
            return other;

        var union = _items.Union(other._items);
        return union.Count == _items.Count ? this : new ParameterSet(union);
    }

    /// <summary>別の集合の要素を除いた集合の作成</summary>
    /// <param name="other">除く引数の集合</param>
    /// <returns>減らない場合は同じ集合となる除いた後の集合</returns>
    internal ParameterSet Except(ParameterSet other)
    {
        if (_items.IsEmpty || other._items.IsEmpty)
            return this;

        var rest = _items.Except(other._items);
        return rest.Count == _items.Count ? this : new ParameterSet(rest);
    }

    /// <inheritdoc />
    public bool Equals(ParameterSet? other) => other is not null && _items.SetEquals(other._items);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is ParameterSet other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = 0;
        foreach (var item in _items)
            hash += SymbolEqualityComparer.Default.GetHashCode(item);

        return hash;
    }

    /// <summary>generic の構築型の引数を元の定義へ正規化</summary>
    /// <param name="parameter">正規化する引数</param>
    /// <returns>元の定義の引数</returns>
    private static IParameterSymbol Normalize(IParameterSymbol parameter) =>
        parameter.OriginalDefinition;
}
