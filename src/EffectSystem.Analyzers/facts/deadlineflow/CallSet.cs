using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>delegate 引数を呼び出した箇所ごとに呼出しへ渡された実引数の由来を持つ不変の表</summary>
internal sealed class CallSet : IEquatable<CallSet>
{
    /// <summary>呼出しの箇所から呼出しの記録への対応</summary>
    private readonly ImmutableDictionary<CallSite, CallRecord> _records;

    /// <summary>表の構築</summary>
    /// <param name="records">呼出しの箇所から呼出しの記録への対応</param>
    private CallSet(ImmutableDictionary<CallSite, CallRecord> records) => _records = records;

    /// <summary>呼出しを含まない表</summary>
    /// <value>空の表</value>
    internal static CallSet Empty { get; } =
        new(ImmutableDictionary.Create<CallSite, CallRecord>());

    /// <summary>表の項目数</summary>
    /// <value>delegate 引数を呼び出した箇所の個数</value>
    internal int Count => _records.Count;

    /// <summary>表の全項目</summary>
    /// <value>呼出しの箇所と呼出しの記録</value>
    internal IEnumerable<KeyValuePair<CallSite, CallRecord>> Items => _records;

    /// <summary>置き換えに実引数が要る引数の集合</summary>
    /// <value>全ての呼出しが依存する引数と実引数の由来が依存する引数を合わせた集合</value>
    internal ParameterSet ReferencedParameters =>
        _records.Values.Aggregate(
            ParameterSet.Empty,
            (set, record) => set.Union(record.ReferencedParameters)
        );

    /// <summary>箇所の呼出しを持つかの判定</summary>
    /// <param name="site">判定する呼出しの箇所</param>
    /// <returns>箇所の記録を持つ場合に true</returns>
    internal bool Contains(CallSite site) => _records.ContainsKey(site);

    /// <summary>呼出しを加えた表の作成</summary>
    /// <param name="site">呼出しの箇所</param>
    /// <param name="record">呼出しの記録</param>
    /// <returns>同じ箇所の既存の記録があれば合流した記録を持つ表</returns>
    internal CallSet Add(CallSite site, CallRecord record)
    {
        var merged = _records.TryGetValue(site, out var existing) ? existing.Join(record) : record;
        return new CallSet(_records.SetItem(site, merged));
    }

    /// <summary>二つの表の和の作成</summary>
    /// <param name="other">合成する表</param>
    /// <returns>同じ箇所の記録は合流した表</returns>
    internal CallSet Union(CallSet other)
    {
        if (other._records.IsEmpty)
            return this;

        return _records.IsEmpty
            ? other
            : other._records.Aggregate(this, (set, entry) => set.Add(entry.Key, entry.Value));
    }

    /// <summary>実引数の由来から引数への依存だけを残した表の作成</summary>
    /// <returns>実引数ごとに依存と箇所の結果への参照だけを持つ表</returns>
    internal CallSet DependenciesOnly() =>
        _records.Aggregate(
            Empty,
            (set, entry) => set.Add(entry.Key, entry.Value.DependenciesOnly())
        );

    /// <summary>呼出しの結果から辿れる全ての実引数の由来の列挙</summary>
    /// <param name="roots">結果が値に含まれる呼出しの箇所の集合</param>
    /// <returns>結果が渡した実引数から結果を通じて推移的に届く全ての呼出しの実引数の由来</returns>
    internal IEnumerable<FlowValue> ArgumentsReachableFrom(SiteSet roots)
    {
        var reached = SiteSet.Empty;
        var pending = roots.Items.Where(Contains).ToList();
        var arguments = new List<FlowValue>();
        for (var index = 0; index < pending.Count; index++)
        {
            var site = pending[index];
            if (reached.Contains(site))
                continue;

            reached = reached.Add(site);
            var record = _records[site];
            arguments.AddRange(record.Arguments);
            pending.AddRange(
                record.Arguments.SelectMany(argument => argument.Invoked.Items).Where(Contains)
            );
        }

        return arguments;
    }

    /// <inheritdoc />
    public bool Equals(CallSet? other) =>
        other is not null
        && _records.Count == other._records.Count
        && _records.All(entry =>
            other._records.TryGetValue(entry.Key, out var record) && entry.Value.Equals(record)
        );

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is CallSet other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() =>
        _records.Aggregate(
            0,
            (hash, entry) => hash + (entry.Key.GetHashCode() ^ entry.Value.GetHashCode())
        );
}
