using TypeModeling.Domain;

namespace EffectSystem.Domain;

/// <summary>効果の実行の終了を成功と想定内の失敗と欠陥と取り消しの四つに分ける閉じた階層</summary>
/// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
/// <typeparam name="TValue">成功したときに返す値の型</typeparam>
[ClosedUnion]
public abstract record EffectExit<TFailure, TValue>
{
    /// <summary>閉じた終了状態の階層外派生を防ぐ構築制限</summary>
    private EffectExit()
    {
    }

    /// <summary>成功して値を返した終了</summary>
    /// <param name="Value">成功して得られた値</param>
    public sealed record Succeeded(TValue Value) : EffectExit<TFailure, TValue>;

    /// <summary>想定内の失敗で終わった終了</summary>
    /// <param name="Failure">起きた想定内の失敗</param>
    public sealed record Failed(TFailure Failure) : EffectExit<TFailure, TValue>;

    /// <summary>回復できないプログラムの欠陥で終わった終了</summary>
    /// <param name="Exception">欠陥として捕えた例外</param>
    public sealed record Defected(Exception Exception) : EffectExit<TFailure, TValue>;

    /// <summary>取り消しで終わった終了</summary>
    public sealed record Canceled : EffectExit<TFailure, TValue>;
}
