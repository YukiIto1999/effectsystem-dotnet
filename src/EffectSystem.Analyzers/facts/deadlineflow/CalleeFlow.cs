using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>一つの呼出し先が持つ timeout の生成と Deadline の置換への流れ</summary>
/// <param name="method">呼び出される method か constructor</param>
/// <param name="summary">呼出し先の要約</param>
/// <param name="frame">factory が返した呼出し先でなければ <c>null</c> となる呼出し先を返した factory の呼出し文脈</param>
internal sealed class CalleeFlow(IMethodSymbol method, UnitSummary summary, DelegateFrame? frame)
{
    /// <summary>呼び出される method</summary>
    /// <value>呼出し先の method か constructor</value>
    internal IMethodSymbol Method { get; } = method;

    /// <summary>呼出し先の要約</summary>
    /// <value>source の本体の要約か framework の timeout 生成面を表す要約</value>
    internal UnitSummary Summary { get; } = summary;

    /// <summary>呼出し先を返した factory の呼出し文脈</summary>
    /// <value>呼出し先が捕捉する factory の引数を実引数で置き換える文脈</value>
    internal DelegateFrame? Frame { get; } = frame;
}
