using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>指定位置へ到達するローカル変数か引数の定義値と引数の呼出し時の値の残存</summary>
/// <param name="values">指定位置へ到達する代入と初期化の値</param>
/// <param name="incoming">引数の呼出し時の値が書き換えられずに残るか、残るとき null でないと確かめられているか</param>
internal sealed class ReachingValues(List<IOperation> values, IncomingState incoming)
{
    /// <summary>指定位置へ到達する代入と初期化の値</summary>
    /// <value>到達する定義値の operation の一覧</value>
    internal List<IOperation> Values { get; } = values;

    /// <summary>呼出し時の値の指定位置での状態</summary>
    /// <value>残らなければ <see cref="IncomingState.None" /> で、残るなら null でないと確かめた後かの区別</value>
    internal IncomingState Incoming { get; } = incoming;

    /// <summary>引数の呼出し時の値が残るかの真偽</summary>
    /// <value>呼出し時の値が指定位置まで書き換えられない場合に true</value>
    internal bool IncomingReaches => Incoming != IncomingState.None;

    /// <summary>残る呼出し時の値が null でないと確かめられたかの真偽</summary>
    /// <value>呼出し時の値が届く全ての経路で合体代入が null でないことを確かめた場合に true</value>
    internal bool IncomingPresent => Incoming == IncomingState.Present;
}
