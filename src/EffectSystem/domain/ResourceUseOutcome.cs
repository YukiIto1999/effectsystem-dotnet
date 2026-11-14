using TypeModeling.Domain;

namespace EffectSystem.Domain;

/// <summary>解放の前に確定していた資源の使用の終了を表す基底型</summary>
/// <remarks>
/// <see cref="EffectExit{TFailure, TValue}"/> の場合を増やさない解放失敗の診断記録
/// 返却された終了と送出された例外の区別
/// </remarks>
/// <typeparam name="TFailure">使用が返す想定内の失敗を表す型</typeparam>
/// <typeparam name="TValue">使用が成功したときに返す値の型</typeparam>
[Closed]
public abstract record ResourceUseOutcome<TFailure, TValue>
{
    /// <summary>定義済みの場合以外を派生させない基底の構築</summary>
    private ResourceUseOutcome() { }

    /// <summary>使用が終了を返したことを表す場合</summary>
    /// <param name="Exit">使用が返した終了の同一インスタンス</param>
    public sealed record Returned(EffectExit<TFailure, TValue> Exit)
        : ResourceUseOutcome<TFailure, TValue>;

    /// <summary>使用が終了を返さず例外を送出したことを表す場合</summary>
    /// <param name="Exception">取り消し例外を含む使用例外の同一インスタンス</param>
    public sealed record Threw(Exception Exception) : ResourceUseOutcome<TFailure, TValue>;
}
