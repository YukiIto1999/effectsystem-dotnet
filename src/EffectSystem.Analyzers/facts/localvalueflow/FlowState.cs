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
    /// <value>到達する source の定義式</value>
    internal List<IOperation> Values { get; } = values;

    /// <summary>後続 operation へ到達可能かの真偽</summary>
    /// <value>後続の評価へ進める場合の true</value>
    internal bool CanContinue { get; } = canContinue;

    /// <summary>本体開始時の値が現在地点まで残るかの真偽</summary>
    /// <value>開始時の値が上書きされずに届く場合の true</value>
    internal bool IncomingReaches { get; } = incomingReaches;
}
