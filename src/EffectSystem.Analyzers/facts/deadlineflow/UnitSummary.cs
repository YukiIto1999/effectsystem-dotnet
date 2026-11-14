using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>呼出し先として観測できる Deadline 由来の遅延の流れの要約</summary>
/// <param name="own">呼出し先自身の引数</param>
/// <param name="returned">戻り値の由来</param>
/// <param name="sink">timeout の生成へ流れる値の引数への依存</param>
/// <param name="replacement">下流へ渡す別の Deadline の生成へ流れる値の引数への依存</param>
/// <param name="memberWrites">field と property へ書き込む値の由来</param>
internal sealed class UnitSummary(
    ParameterSet own,
    FlowValue returned,
    FlowValue sink,
    FlowValue replacement,
    IReadOnlyDictionary<ISymbol, FlowValue> memberWrites
)
{
    /// <summary>何も流れない要約</summary>
    /// <value>固定点計算の初期値</value>
    internal static UnitSummary Empty { get; } =
        new(
            ParameterSet.Empty,
            FlowValue.None,
            FlowValue.None,
            FlowValue.None,
            new Dictionary<ISymbol, FlowValue>(SymbolEqualityComparer.Default)
        );

    /// <summary>呼出し先自身の引数</summary>
    /// <value>実引数で置き換える引数の集合</value>
    internal ParameterSet Own { get; } = own;

    /// <summary>戻り値の由来</summary>
    /// <value>呼出し先の引数への依存を含む値</value>
    internal FlowValue Return { get; } = returned;

    /// <summary>timeout の生成へ流れる値</summary>
    /// <value>遅延として使われる引数と delegate 引数の依存だけを持つ値</value>
    internal FlowValue Sink { get; } = sink;

    /// <summary>下流へ渡す別の Deadline の生成へ流れる値</summary>
    /// <value>置換される Deadline の材料になる引数と delegate 引数の依存だけを持つ値</value>
    internal FlowValue Replacement { get; } = replacement;

    /// <summary>field と property へ書き込む値の由来</summary>
    /// <value>書込み先ごとの呼出し先の引数への依存を含む値</value>
    internal IReadOnlyDictionary<ISymbol, FlowValue> MemberWrites { get; } = memberWrites;

    /// <summary>framework の timeout 生成面を表す要約</summary>
    /// <param name="durations">遅延を受ける framework の引数</param>
    /// <returns>遅延を受ける引数だけが timeout の生成へ流れる要約</returns>
    internal static UnitSummary ForTimeoutSink(ParameterSet durations) =>
        new(
            durations,
            FlowValue.None,
            FlowValue.None with
            {
                Depends = durations,
            },
            FlowValue.None,
            Empty.MemberWrites
        );

    /// <summary>固定点計算の収束判定のための内容比較</summary>
    /// <param name="other">比較する要約</param>
    /// <returns>全ての流れが一致する場合に true</returns>
    internal bool SameAs(UnitSummary other) =>
        Return.Equals(other.Return)
        && Sink.Equals(other.Sink)
        && Replacement.Equals(other.Replacement)
        && MemberWrites.Count == other.MemberWrites.Count
        && MemberWrites.All(write =>
            other.MemberWrites.TryGetValue(write.Key, out var value) && write.Value.Equals(value)
        );
}
