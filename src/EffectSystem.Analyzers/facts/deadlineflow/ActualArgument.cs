using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>呼出し先の引数へ束縛される実引数の由来</summary>
/// <param name="Parameter">実引数を受け取る呼出し先の引数</param>
/// <param name="Value">実引数の値の由来</param>
/// <param name="Operation">由来だけが分かる場合は <c>null</c> となる delegate の呼出し先を解決する実引数の式</param>
internal readonly record struct ActualArgument(
    IParameterSymbol Parameter,
    FlowValue Value,
    IOperation? Operation
);
