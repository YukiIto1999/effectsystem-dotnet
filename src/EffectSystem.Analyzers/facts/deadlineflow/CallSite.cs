using System;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>delegate 引数を呼び出す箇所を呼出し先の要約を適用した呼出しの連鎖で区別する識別子</summary>
internal sealed class CallSite : IEquatable<CallSite>
{
    /// <summary>箇所の operation に続いて要約を適用した呼出しを内側から外側へ並べた operation</summary>
    private readonly ImmutableArray<IOperation> _path;

    /// <summary>識別子の構築</summary>
    /// <param name="path">箇所の operation に続いて要約を適用した呼出しを内側から外側へ並べた operation</param>
    private CallSite(ImmutableArray<IOperation> path) => _path = path;

    /// <summary>箇所を表す呼出しの operation</summary>
    /// <value>要約を適用した呼出しの文脈を含まず箇所自身だけを指す operation</value>
    internal IOperation Operation => _path[0];

    /// <summary>箇所の連鎖が operation を含む判定</summary>
    /// <param name="operation">連鎖に含まれるか調べる operation</param>
    /// <returns>箇所自身か要約を適用した呼出しに同じ operation がある場合に true</returns>
    internal bool Contains(IOperation operation) => _path.Contains(operation);

    /// <summary>要約を適用していない箇所の識別子の作成</summary>
    /// <param name="operation">delegate 引数を呼び出す operation</param>
    /// <returns>箇所の operation だけを持つ識別子</returns>
    internal static CallSite Of(IOperation operation) => new([operation]);

    /// <summary>箇所を含む要約を別の呼出しの文脈へ適用した識別子の作成</summary>
    /// <param name="context">要約を適用する呼出しの文脈</param>
    /// <returns>文脈の呼出しを外側に加えた識別子で再帰により既に含む呼出しは加えない</returns>
    internal CallSite Through(CallSite context)
    {
        var added = context._path.Where(operation => !_path.Contains(operation)).ToImmutableArray();
        return added.IsEmpty ? this : new CallSite(_path.AddRange(added));
    }

    /// <inheritdoc />
    public bool Equals(CallSite? other) => other is not null && _path.SequenceEqual(other._path);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is CallSite other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() =>
        _path.Aggregate(
            0,
            (hash, operation) => (hash * 31) + RuntimeHelpers.GetHashCode(operation)
        );
}
