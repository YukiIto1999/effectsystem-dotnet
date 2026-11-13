using System;
using System.Collections.Immutable;
using System.Linq;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>delegate 引数を呼び出す一つの箇所が呼出し先へ渡した実引数の記録</summary>
/// <param name="callees">呼出す delegate 値が依存する呼出し元の引数</param>
/// <param name="arguments">呼出しの位置順の実引数の由来</param>
/// <param name="origin">実引数の式と式を含む本体を呼び出した文脈で特定できなければ <c>null</c> となる由来</param>
/// <param name="opaque">呼出し先を表現の限界で特定できず渡した実引数を結果へ運び得るものとして扱う記録なら true</param>
internal sealed class CallRecord(
    ParameterSet callees,
    ImmutableArray<FlowValue> arguments,
    CallOrigin? origin,
    bool opaque
) : IEquatable<CallRecord>
{
    /// <summary>呼出す delegate 値が依存する引数</summary>
    /// <value>実引数の delegate で置き換える引数</value>
    internal ParameterSet Callees { get; } = callees;

    /// <summary>呼出しの位置順の実引数の由来</summary>
    /// <value>呼出しの記録と箇所ごとの結果を含まない由来</value>
    internal ImmutableArray<FlowValue> Arguments { get; } = arguments;

    /// <summary>実引数の式と式を含む本体を呼び出した文脈</summary>
    /// <value>渡された delegate の呼出し先を解決する由来で特定できなければ null</value>
    internal CallOrigin? Origin { get; } = origin;

    /// <summary>呼出し先を特定できない記録</summary>
    /// <value>実引数の由来を結果へ運び得るものとして扱う記録なら true</value>
    internal bool Opaque { get; } = opaque;

    /// <summary>置き換えに実引数が要る引数の集合</summary>
    /// <value>呼出す引数と実引数の由来が依存する引数を合わせた集合</value>
    internal ParameterSet ReferencedParameters =>
        Arguments.Aggregate(Callees, (set, argument) => set.Union(argument.ReferencedParameters));

    /// <summary>同じ箇所の二つの記録の合流</summary>
    /// <param name="other">合流する記録</param>
    /// <returns>呼出す引数を合わせ実引数の由来を位置ごとに合流し由来が異なれば由来を特定できない記録</returns>
    internal CallRecord Join(CallRecord other) =>
        new(
            Callees.Union(other.Callees),
            JoinPositions(Arguments, other.Arguments),
            SameOrigin(Origin, other.Origin) ? Origin : null,
            Opaque || other.Opaque
        );

    /// <summary>実引数の由来から引数への依存だけを残した記録の作成</summary>
    /// <returns>実引数ごとに依存と箇所の結果への参照だけを持ち由来を保つ記録</returns>
    internal CallRecord DependenciesOnly() =>
        new(
            Callees,
            [.. Arguments.Select(argument => argument.DependenciesOnly())],
            Origin,
            Opaque
        );

    /// <inheritdoc />
    public bool Equals(CallRecord? other) =>
        other is not null
        && Callees.Equals(other.Callees)
        && Opaque == other.Opaque
        && Arguments.SequenceEqual(other.Arguments)
        && SameOrigin(Origin, other.Origin);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is CallRecord other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() =>
        Arguments.Aggregate(
            Callees.GetHashCode(),
            (hash, argument) => (hash * 31) + argument.GetHashCode()
        );

    /// <summary>二つの由来の一致の判定</summary>
    /// <param name="first">一方の由来</param>
    /// <param name="second">他方の由来</param>
    /// <returns>どちらも特定できないか同じ内容の由来の場合に true</returns>
    private static bool SameOrigin(CallOrigin? first, CallOrigin? second) =>
        first is { } left && second is { } right
            ? left.Equals(right)
            : first is null && second is null;

    /// <summary>二つの位置順の実引数の由来を位置ごとに合流した配列の作成</summary>
    /// <param name="first">一方の位置順の実引数の由来</param>
    /// <param name="second">他方の位置順の実引数の由来</param>
    /// <returns>長い方の個数を持ち足りない位置は由来なしとして合流した配列</returns>
    private static ImmutableArray<FlowValue> JoinPositions(
        ImmutableArray<FlowValue> first,
        ImmutableArray<FlowValue> second
    ) =>
        [
            .. Enumerable
                .Range(0, Math.Max(first.Length, second.Length))
                .Select(index => PositionOf(first, index).Join(PositionOf(second, index))),
        ];

    /// <summary>位置の実引数の由来</summary>
    /// <param name="arguments">位置順の実引数の由来</param>
    /// <param name="index">位置</param>
    /// <returns>位置が範囲外なら由来なしとなる位置の実引数の由来</returns>
    private static FlowValue PositionOf(ImmutableArray<FlowValue> arguments, int index) =>
        index < arguments.Length ? arguments[index] : FlowValue.None;
}
