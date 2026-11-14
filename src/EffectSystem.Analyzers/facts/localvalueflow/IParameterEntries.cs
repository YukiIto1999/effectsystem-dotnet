using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>引数の呼出し時の値が本体の開始時に null か null でないかを呼出し側が確かめたかの問合せ</summary>
/// <remarks>本体の解析が引数ごとの開始状態を呼出し側の文脈から決めるための唯一の入口で、単独の解析は問い合わせず全ての引数を未確認とする規則</remarks>
internal interface IParameterEntries
{
    /// <summary>引数の呼出し時の値の開始状態</summary>
    /// <param name="parameter">本体が参照する引数</param>
    /// <returns>呼出し側が非 null と確かめた値なら <see cref="IncomingState.Present" /> で、null と確かめた値なら <see cref="IncomingState.Null" /> で、他は <see cref="IncomingState.Unfiltered" /></returns>
    IncomingState EntryOf(IParameterSymbol parameter);
}
