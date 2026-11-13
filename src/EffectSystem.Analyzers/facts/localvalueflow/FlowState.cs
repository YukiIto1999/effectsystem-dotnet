using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>分岐間の到達値フロー状態</summary>
/// <param name="values">現在地点へ到達する値</param>
/// <param name="canContinue">現在地点から処理を継続できるかの真偽</param>
/// <param name="incomingReaches">本体開始時の値が書き換えられずに現在地点へ届くかの真偽</param>
internal sealed class FlowState(
    List<IOperation> values,
    bool canContinue,
    bool incomingReaches = false
)
{
    /// <summary>現在地点へ到達可能な値集合</summary>
    internal List<IOperation> Values { get; } = values;

    /// <summary>後続 operation へ到達可能かの真偽</summary>
    internal bool CanContinue { get; } = canContinue;

    /// <summary>本体開始時の値が現在地点まで残るかの真偽</summary>
    /// <value>開始時の値が上書きされずに届く場合の true</value>
    internal bool IncomingReaches { get; } = incomingReaches;

    /// <summary>分岐更新用の独立状態複製</summary>
    /// <returns>値集合を複製した到達状態</returns>
    internal FlowState Copy() => new([.. Values], CanContinue, IncomingReaches);
}
