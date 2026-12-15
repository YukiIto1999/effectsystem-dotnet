using System;
using System.Collections.Immutable;
using System.Linq;

namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>完全一致の名前と接頭辞で表すメソッド名の型</summary>
internal sealed class MethodNamePattern
{
    /// <summary>完全一致で照合するメソッド名の集合</summary>
    private readonly ImmutableHashSet<string> names;

    /// <summary>接頭辞で照合するメソッド名の先頭</summary>
    private readonly ImmutableArray<string> prefixes;

    /// <summary>完全一致の名前と接頭辞からの構築</summary>
    /// <param name="names">完全一致で照合するメソッド名</param>
    /// <param name="prefixes">接頭辞で照合するメソッド名の先頭</param>
    internal MethodNamePattern(string[] names, string[] prefixes)
    {
        this.names = ImmutableHashSet.Create(StringComparer.Ordinal, names);
        this.prefixes = ImmutableArray.Create(prefixes);
    }

    /// <summary>完全一致の名前だけの型</summary>
    /// <param name="names">完全一致で照合するメソッド名</param>
    /// <returns>名前のどれかに一致するメソッド名の型</returns>
    internal static MethodNamePattern Names(params string[] names) => new(names, []);

    /// <summary>接頭辞だけの型</summary>
    /// <param name="prefixes">接頭辞で照合するメソッド名の先頭</param>
    /// <returns>接頭辞のどれかで始まるメソッド名の型</returns>
    internal static MethodNamePattern Prefixes(params string[] prefixes) => new([], prefixes);

    /// <summary>メソッド名の照合</summary>
    /// <param name="name">照合するメソッド名</param>
    /// <returns>名前に一致するか接頭辞で始まるなら true</returns>
    internal bool Matches(string name) =>
        names.Contains(name)
        || prefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));
}
