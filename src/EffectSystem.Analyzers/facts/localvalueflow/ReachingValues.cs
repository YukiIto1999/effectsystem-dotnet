using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>指定位置へ到達するローカル変数か引数の定義値と引数の呼出し時の値の残存</summary>
/// <param name="values">指定位置へ到達する代入と初期化の値</param>
/// <param name="incomingReaches">引数の呼出し時の値が書き換えられずに残る場合に true</param>
internal sealed class ReachingValues(List<IOperation> values, bool incomingReaches)
{
    /// <summary>指定位置へ到達する代入と初期化の値</summary>
    /// <value>到達する定義値の operation の一覧</value>
    internal List<IOperation> Values { get; } = values;

    /// <summary>引数の呼出し時の値が残るかの真偽</summary>
    /// <value>呼出し時の値が指定位置まで書き換えられない場合に true</value>
    internal bool IncomingReaches { get; } = incomingReaches;
}
