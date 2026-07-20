using EffectSystem.Domain;

namespace EffectSystem.Application;

/// <summary>現在時刻を与える能力の port</summary>
public interface IClock
{
    /// <summary>現在時刻の取得</summary>
    /// <returns>取得した現在の時点</returns>
    DateTimeOffset Now();
}

/// <summary>現在時刻の能力を環境から読むことを表す要求</summary>
public interface IRequireClock : IEffectRequirements
{
    /// <summary>環境が与える現在時刻の能力</summary>
    /// <value>現在時刻を読み取る能力</value>
    IClock Clock { get; }
}

/// <summary>現在時刻を効果として読む能力アクセサ</summary>
/// <remarks>純粋核が時刻を直に呼ばず型に <see cref="IRequireClock"/> を要求して宣言的に時刻を読むための入口</remarks>
public static class Clock
{
    /// <summary>環境の能力からの現在時刻の読み取り</summary>
    /// <typeparam name="TRequirements">現在時刻の能力を備えた要求</typeparam>
    /// <typeparam name="TFailure">計算が属する想定内の失敗の型</typeparam>
    /// <returns>実行時に環境から現在時刻を読む効果の記述</returns>
    public static Effect<TRequirements, TFailure, DateTimeOffset> Now<TRequirements, TFailure>()
        where TRequirements : IRequireClock =>
        new EffectContext<TRequirements, TFailure>().Access(
            requirements => new EffectContext<NoRequirements, TFailure>().Succeed(requirements.Clock.Now()));
}
