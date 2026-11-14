using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>using の資源の静的な型と実行時の型と解放 pattern を束縛する source の位置</summary>
/// <param name="Declared">compiler が解放 pattern を探す変数か式の静的な型で不明なら <c>null</c></param>
/// <param name="Dispatch">実行時の型が確定していればその型で未確定なら静的な型</param>
/// <param name="Exact">実行時の型が <paramref name="Dispatch"/> に確定している真偽</param>
/// <param name="Reference">資源の値を再び束縛する変数の名前か資源の式で取得できなければ <c>null</c></param>
/// <param name="Model">資源の operation が属する意味 model で取得できなければ <c>null</c></param>
/// <param name="Position">資源の参照を束縛する文脈を決める source の位置</param>
internal sealed record ResourceReceiver(
    ITypeSymbol? Declared,
    ITypeSymbol? Dispatch,
    bool Exact,
    ExpressionSyntax? Reference,
    SemanticModel? Model,
    int Position
);
