using EffectSystem.Domain;

namespace EffectSystem.Application;

/// <summary>現在時刻を取得する処理の抽象化</summary>
public interface IClock
{
    /// <summary>現在時刻の取得</summary>
    /// <returns>実装が提供する現在時刻</returns>
    DateTimeOffset Now();
}

/// <summary><c>Effect</c> の実行環境が <see cref="IClock"/> を提供することを表す要件</summary>
public interface IRequireClock : IEffectRequirements
{
    /// <summary>現在時刻を取得する実装</summary>
    /// <value>実行環境に設定された <see cref="IClock"/></value>
    IClock Clock { get; }
}

/// <summary>現在時刻の取得の <c>Effect</c> としての記述</summary>
/// <remarks><see cref="IRequireClock"/> を型引数の制約に使い、時刻への依存を型に残す形</remarks>
public static class Clock
{
    /// <summary>実行時の <see cref="IRequireClock.Clock"/> からの現在時刻の取得</summary>
    /// <typeparam name="TRequirements"><see cref="IClock"/> を提供する実行環境の型</typeparam>
    /// <typeparam name="TFailure">処理が使う想定内の失敗の型</typeparam>
    /// <returns>実行するまで時刻を取得しない <c>Effect</c></returns>
    public static Effect<TRequirements, TFailure, DateTimeOffset> Now<TRequirements, TFailure>()
        where TRequirements : IRequireClock =>
        new EffectContext<TRequirements, TFailure>().Access(requirements =>
            new EffectContext<NoRequirements, TFailure>().Succeed(requirements.Clock.Now())
        );
}
