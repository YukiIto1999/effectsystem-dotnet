namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>本体の開始時の値が現在地点へ届くか、届くとき null か null でないと確かめられているか</summary>
/// <remarks>
/// 経路の合流では、同じ状態はそのまま、届かない状態は他方の状態に、異なる届く状態は未確認になる規則
/// 届く状態の null の有無は、合体代入が null でないと確かめた後か、呼出し側が確かめた開始状態に限り確認済みとする規則
/// </remarks>
internal enum IncomingState
{
    /// <summary>開始時の値が書き換えられて届かない状態</summary>
    None,

    /// <summary>開始時の値が届き、届く全ての経路で null でないと確かめた状態</summary>
    Present,

    /// <summary>開始時の値が届き、届く全ての経路で null と確かめた状態</summary>
    Null,

    /// <summary>開始時の値が届き、null かどうか確かめられていない状態</summary>
    Unfiltered,
}
