using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>ローカル変数か引数への書込み一件</summary>
/// <param name="value">値を特定できない書込みでは <c>null</c> となる書き込む値</param>
/// <param name="site">書込みを行う operation</param>
/// <param name="flowable">代入か初期化として到達定義で位置を追える書込みの真偽</param>
internal sealed class VariableWrite(IOperation? value, IOperation site, bool flowable)
{
    /// <summary>書き込む値</summary>
    /// <value>値を特定できない書込みでは null</value>
    internal IOperation? Value { get; } = value;

    /// <summary>書込みを行う operation</summary>
    /// <value>代入・初期化・複合代入・参照渡しの operation</value>
    internal IOperation Site { get; } = site;

    /// <summary>到達定義で位置を追える書込みの真偽</summary>
    /// <value>単純代入か宣言の初期化なら true で複合代入・参照渡し・増減・分解なら false</value>
    internal bool Flowable { get; } = flowable;
}
