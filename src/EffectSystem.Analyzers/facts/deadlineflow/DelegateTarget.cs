using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>delegate が呼び出す method と method group が束縛した受信側の式</summary>
/// <param name="method">呼び出される匿名関数・local function・method</param>
/// <param name="instance">静的な method や匿名関数では <c>null</c> となる method group が束縛した受信側の式</param>
/// <param name="frame">呼出し文脈に束縛されない target なら <c>null</c> となる target を含む本体か target を返した factory の呼出し文脈</param>
internal sealed class DelegateTarget(
    IMethodSymbol method,
    IOperation? instance,
    DelegateFrame? frame
)
{
    /// <summary>呼び出される method</summary>
    /// <value>匿名関数・local function・method group の method</value>
    internal IMethodSymbol Method { get; } = method;

    /// <summary>method group が束縛した受信側の式</summary>
    /// <value>静的な method や匿名関数では null</value>
    internal IOperation? Instance { get; } = instance;

    /// <summary>target を含む本体か target を返した factory の呼出し文脈</summary>
    /// <value>受信側の式と匿名関数が捕捉する引数を実引数で置き換える文脈</value>
    internal DelegateFrame? Frame { get; } = frame;
}
