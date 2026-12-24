using TypeModeling.Domain;

namespace EffectSystem.Domain;

/// <summary><c>Effect</c> の実行結果を表す基底型</summary>
/// <remarks>実行結果は成功、想定内の失敗、予期しない例外、キャンセルのいずれか</remarks>
/// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
/// <typeparam name="TValue">成功したときに返す値の型</typeparam>
[Closed]
public abstract record EffectExit<TFailure, TValue>
{
    /// <summary>定義済みの実行結果以外を派生させない基底の構築</summary>
    private EffectExit() { }

    /// <summary>処理が成功したことを表す結果</summary>
    /// <param name="Value">処理が返した成功値</param>
    public sealed record Succeeded(TValue Value) : EffectExit<TFailure, TValue>;

    /// <summary>処理が想定内の失敗で終了したことを表す結果</summary>
    /// <param name="Failure">処理が返した失敗</param>
    public sealed record Failed(TFailure Failure) : EffectExit<TFailure, TValue>;

    /// <summary>処理が予期しない例外で終了したことを表す結果</summary>
    /// <param name="Exception">予期しない失敗を表す例外</param>
    public sealed record Defected(Exception Exception) : EffectExit<TFailure, TValue>
    {
        /// <summary>例外の等値による判定</summary>
        /// <remarks>等値を定義しない例外では、同じインスタンスを持つ欠陥だけが等しい</remarks>
        /// <param name="other">比べる結果</param>
        /// <returns>例外が等しい欠陥なら true</returns>
        public bool Equals(Defected? other) =>
            base.Equals(other) && Equals(Exception, other.Exception);

        /// <summary>例外の hash code</summary>
        /// <returns>等しい欠陥で一致する値</returns>
        public override int GetHashCode() => Exception.GetHashCode();
    }

    /// <summary>処理が取り消されたことを表す結果</summary>
    public sealed record Canceled : EffectExit<TFailure, TValue>
    {
        /// <summary>runtime の帰属判定まで値で運ぶ、効果の内側で送出された取り消し例外</summary>
        /// <value>終了値として返された取り消しでは null となる元の取り消し例外</value>
        internal OperationCanceledException? Thrown { get; init; }

        /// <summary>元の取り消し例外の等値による判定</summary>
        /// <remarks>終了値として返された取り消しどうしは等しい</remarks>
        /// <param name="other">比べる結果</param>
        /// <returns>元の取り消し例外が等しいか、どちらにも無い取り消しなら true</returns>
        public bool Equals(Canceled? other) => base.Equals(other) && Equals(Thrown, other.Thrown);

        /// <summary>元の取り消し例外の hash code</summary>
        /// <returns>等しい取り消しで一致する値</returns>
        public override int GetHashCode() => Thrown?.GetHashCode() ?? 0;
    }
}
