using System.Collections.Generic;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>分岐間の到達値フロー状態</summary>
/// <param name="values">現在地点へ到達する定義値と各定義値が null でないと確かめられているか</param>
/// <param name="canContinue">現在地点から処理を継続できるかの真偽</param>
/// <param name="incoming">本体開始時の値が書き換えられずに現在地点へ届くか、届くとき null か null でないと確かめられているか</param>
internal sealed class FlowState(
    List<ReachingDefinition> values,
    bool canContinue,
    IncomingState incoming = IncomingState.None
)
{
    /// <summary>現在地点へ到達可能な定義値の集合</summary>
    /// <value>到達する source の定義式と、各定義式が届く全ての経路で null でないと確かめられているかの区別</value>
    internal List<ReachingDefinition> Values { get; } = values;

    /// <summary>後続 operation へ到達可能かの真偽</summary>
    /// <value>後続の評価へ進める場合の true</value>
    internal bool CanContinue { get; } = canContinue;

    /// <summary>本体開始時の値の現在地点での状態</summary>
    /// <value>届かなければ <see cref="IncomingState.None" /> で、届くなら null か null でないと確かめた後かの区別</value>
    internal IncomingState Incoming { get; } = incoming;

    /// <summary>本体開始時の値が現在地点まで残るかの真偽</summary>
    /// <value>開始時の値が上書きされずに届く場合の true</value>
    internal bool IncomingReaches => Incoming != IncomingState.None;
}
