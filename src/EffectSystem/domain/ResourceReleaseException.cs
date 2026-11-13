namespace EffectSystem.Domain;

/// <summary>使用の終了を保ったままの資源の解放の失敗を表す欠陥</summary>
/// <remarks>
/// <see cref="EffectContext{TRequirements, TFailure}.AcquireRelease{TResource, TValue}"/> の資源か実行境界が所有する期限と親の取り消しの通知の解放失敗による <c>Defected</c> の内容
/// <see cref="UseOutcome"/> による使用の終了の観測
/// <see cref="Exception.InnerException"/> による解放例外の観測
/// 資源の取得と使用を組み立てた箇所か、期限と親の取り消しの通知を所有する実行境界に固定される型引数
/// </remarks>
/// <typeparam name="TFailure">使用が返す想定内の失敗を表す型</typeparam>
/// <typeparam name="TValue">使用が成功したときに返す値の型</typeparam>
public sealed class ResourceReleaseException<TFailure, TValue> : Exception
{
    /// <summary>使用の終了と解放の失敗を保持する欠陥の構築</summary>
    /// <param name="useOutcome">解放の前に確定していた使用の終了</param>
    /// <param name="releaseFailure">解放処理が送出した例外</param>
    internal ResourceReleaseException(ResourceUseOutcome<TFailure, TValue> useOutcome, Exception releaseFailure)
        : base("資源の解放に失敗した。", releaseFailure) =>
        UseOutcome = useOutcome;

    /// <summary>解放の前に確定していた使用の終了</summary>
    /// <value>使用が返した終了か送出した例外の同一インスタンスを持つ記録</value>
    public ResourceUseOutcome<TFailure, TValue> UseOutcome { get; }
}
