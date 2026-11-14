namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>本体の開始時の値が現在地点へ届くか、届くとき null でないと確かめられているか</summary>
/// <remarks>経路の合流では、値が小さい順に None と Present と Unfiltered の大きい方になる順序</remarks>
internal enum IncomingState
{
    /// <summary>開始時の値が書き換えられて届かない状態</summary>
    None,

    /// <summary>開始時の値が届き、届く全ての経路で合体代入が null でないと確かめた後の状態</summary>
    Present,

    /// <summary>開始時の値が届き、null かどうか確かめられていない状態</summary>
    Unfiltered,
}
