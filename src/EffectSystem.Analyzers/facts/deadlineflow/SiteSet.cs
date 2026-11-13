using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>delegate 引数を呼び出す箇所の不変集合</summary>
internal sealed class SiteSet : IEquatable<SiteSet>
{
    /// <summary>呼出しの連鎖まで区別した箇所の集合</summary>
    private readonly ImmutableHashSet<CallSite> _items;

    /// <summary>集合の構築</summary>
    /// <param name="items">呼出しの連鎖まで区別した箇所の集合</param>
    private SiteSet(ImmutableHashSet<CallSite> items) => _items = items;

    /// <summary>箇所を含まない集合</summary>
    /// <value>空の集合</value>
    internal static SiteSet Empty { get; } = new(ImmutableHashSet.Create<CallSite>());

    /// <summary>集合の要素数</summary>
    /// <value>含まれる箇所の個数</value>
    internal int Count => _items.Count;

    /// <summary>集合の全要素</summary>
    /// <value>含まれる箇所</value>
    internal IEnumerable<CallSite> Items => _items;

    /// <summary>箇所が集合に含まれるかの判定</summary>
    /// <param name="site">判定する箇所</param>
    /// <returns>同じ箇所を含む場合に true</returns>
    internal bool Contains(CallSite site) => _items.Contains(site);

    /// <summary>箇所を加えた集合の作成</summary>
    /// <param name="site">加える箇所</param>
    /// <returns>既に含む場合は同じ集合となる箇所を含む集合</returns>
    internal SiteSet Add(CallSite site)
    {
        var added = _items.Add(site);
        return ReferenceEquals(added, _items) ? this : new SiteSet(added);
    }

    /// <summary>二つの集合の和集合の作成</summary>
    /// <param name="other">合成する集合</param>
    /// <returns>増えない場合は同じ集合となるどちらかに含まれる箇所の集合</returns>
    internal SiteSet Union(SiteSet other)
    {
        if (other._items.IsEmpty)
            return this;

        if (_items.IsEmpty)
            return other;

        var union = _items.Union(other._items);
        return union.Count == _items.Count ? this : new SiteSet(union);
    }

    /// <inheritdoc />
    public bool Equals(SiteSet? other) => other is not null && _items.SetEquals(other._items);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is SiteSet other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() =>
        _items.Aggregate(0, (hash, site) => hash + site.GetHashCode());
}
