using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>delegate への一つの呼出しとその実引数の由来と式</summary>
/// <param name="Site">呼出しの箇所</param>
/// <param name="Flows">呼出しの位置順の実引数の由来</param>
/// <param name="Origin">実引数の式と式を含む本体を呼び出した文脈で特定できなければ <c>null</c> となる由来</param>
internal readonly record struct DelegateCall(
    CallSite Site,
    ImmutableArray<FlowValue> Flows,
    CallOrigin? Origin
)
{
    /// <summary>呼出し先の本体の式が引数を実引数へ辿るための呼出し文脈の作成</summary>
    /// <param name="target">呼び出される匿名関数・local function・method</param>
    /// <param name="lexical">呼出し先を作った本体の呼出し文脈で根の本体で作られたか不明なら null</param>
    /// <returns>実引数の式を特定できなければ <c>null</c> となる呼出し先の引数を実引数の式へ束縛し捕捉する変数を作った文脈へ辿る文脈</returns>
    internal DelegateFrame? FrameFor(IMethodSymbol target, DelegateFrame? lexical) =>
        Origin is { } origin
            ? new DelegateFrame(Site.Operation, target, origin.Operands, origin.Context, lexical)
            : null;
}
