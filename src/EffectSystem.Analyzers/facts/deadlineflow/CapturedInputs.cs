using System.Collections.Immutable;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>追跡を打ち切った呼出しが返す delegate が捕捉し得る実引数</summary>
/// <param name="Arguments">打ち切った呼出しの実引数</param>
/// <param name="Frame">実引数の式を含む本体の呼出し文脈で最上位の式なら <c>null</c></param>
internal readonly record struct CapturedInputs(
    ImmutableArray<CallArgument> Arguments,
    DelegateFrame? Frame
);
