using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>呼出し先の引数へ束縛される実引数の由来</summary>
/// <param name="Parameter">実引数を受け取る呼出し先の引数</param>
/// <param name="Value">実引数の値の由来</param>
internal readonly record struct ActualArgument(IParameterSymbol Parameter, FlowValue Value);
