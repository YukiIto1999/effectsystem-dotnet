using System.Collections.Generic;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>指定位置へ到達するローカル変数か引数の定義値と引数の呼出し時の値の残存</summary>
/// <param name="values">指定位置へ到達する代入と初期化の値と各定義値が null でないと確かめられているか</param>
/// <param name="incoming">引数の呼出し時の値が書き換えられずに残るか、残るとき null か null でないと確かめられているか</param>
internal sealed class ReachingValues(List<ReachingDefinition> values, IncomingState incoming)
{
    /// <summary>指定位置へ到達する代入と初期化の値</summary>
    /// <value>到達する定義値の operation と、各定義値が届く全ての経路で null でないと確かめられているかの区別の一覧</value>
    internal List<ReachingDefinition> Values { get; } = values;

    /// <summary>呼出し時の値の指定位置での状態</summary>
    /// <value>残らなければ <see cref="IncomingState.None" /> で、残るなら null か null でないと確かめた後かの区別</value>
    internal IncomingState Incoming { get; } = incoming;

    /// <summary>引数の呼出し時の値が残るかの真偽</summary>
    /// <value>呼出し時の値が指定位置まで書き換えられない場合に true</value>
    internal bool IncomingReaches => Incoming != IncomingState.None;

    /// <summary>残る呼出し時の値が null でないと確かめられたかの真偽</summary>
    /// <value>呼出し時の値が届く全ての経路で合体代入が null でないことを確かめた場合に true</value>
    internal bool IncomingPresent => Incoming == IncomingState.Present;
}
