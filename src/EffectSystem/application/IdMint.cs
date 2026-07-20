using EffectSystem.Domain;

namespace EffectSystem.Application;

/// <summary>時間順序つきの識別子を採番する能力の port</summary>
public interface IIdMint
{
    /// <summary>次の時間順序つきの識別子の採番</summary>
    /// <returns>採番した識別子</returns>
    SequentialId Mint();
}

/// <summary>識別子の採番の能力を環境から読むことを表す要求</summary>
public interface IRequireIdMint : IEffectRequirements
{
    /// <summary>環境が与える識別子の採番の能力</summary>
    /// <value>時間順序つき識別子を採番する能力</value>
    IIdMint IdMint { get; }
}

/// <summary>識別子の採番を効果として行う能力アクセサ</summary>
/// <remarks>純粋核が採番を直に呼ばず型に <see cref="IRequireIdMint"/> を要求して宣言的に採番するための入口</remarks>
public static class IdMint
{
    /// <summary>環境の能力からの次の識別子の採番</summary>
    /// <typeparam name="TRequirements">採番の能力を備えた要求</typeparam>
    /// <typeparam name="TFailure">計算が属する想定内の失敗の型</typeparam>
    /// <returns>実行時に環境から次の識別子を採番する効果の記述</returns>
    public static Effect<TRequirements, TFailure, SequentialId> Mint<TRequirements, TFailure>()
        where TRequirements : IRequireIdMint =>
        new EffectContext<TRequirements, TFailure>().Access(
            requirements => new EffectContext<NoRequirements, TFailure>().Succeed(requirements.IdMint.Mint()));
}
