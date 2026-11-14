using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>変数へ到達する定義値と、その定義値が届く経路で null でないと確かめられているか</summary>
/// <param name="Value">変数へ到達する代入か初期化の値</param>
/// <param name="Present">定義値が届く全ての経路で、合体代入が代入先の null でないことを確かめた後の場合に true</param>
/// <remarks>
/// 経路の合流では確かめていない経路が一つでもあれば確かめていない状態になる規則
/// 定義値を書き換える代入は新しい確かめていない定義値を作るので、確認済みの状態を引き継がない規則
/// 確認済みでない定義値の null の有無は式の形からだけ証明する規則
/// </remarks>
internal readonly record struct ReachingDefinition(IOperation Value, bool Present);
