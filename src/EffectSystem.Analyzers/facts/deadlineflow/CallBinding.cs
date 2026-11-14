using System.Collections.Immutable;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>呼出し先自身の引数を一つの呼出しの実引数へ束縛する文脈</summary>
/// <param name="Own">呼出し先自身の引数</param>
/// <param name="Site">要約を適用する呼出しの箇所</param>
/// <param name="Unit">置き換える値が要約そのものである呼出し先の単位で要約そのものでなければ <c>null</c> となる単位</param>
/// <param name="Frame">実引数の式と呼出し先を持つ呼出し文脈で実引数の式を特定できなければ <c>null</c> となる文脈</param>
/// <param name="Actuals">呼出し先の引数へ束縛される実引数の由来</param>
internal readonly record struct CallBinding(
    ParameterSet Own,
    CallSite Site,
    DeadlineUnit? Unit,
    DelegateFrame? Frame,
    ImmutableArray<ActualArgument> Actuals
);
