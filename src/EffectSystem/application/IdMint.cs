using EffectSystem.Domain;

namespace EffectSystem.Application;

/// <summary>時刻に基づいて並べられる識別子の生成を抽象化する</summary>
public interface IIdMint
{
    /// <summary>新しい識別子を生成する</summary>
    /// <returns>生成された識別子</returns>
    SequentialId Mint();
}

/// <summary><c>Effect</c> の実行環境が <see cref="IIdMint"/> を提供することを表す</summary>
public interface IRequireIdMint : IEffectRequirements
{
    /// <summary>識別子を生成する実装</summary>
    /// <value>実行環境に設定された <see cref="IIdMint"/></value>
    IIdMint IdMint { get; }
}

/// <summary>識別子の生成を <c>Effect</c> として記述する</summary>
/// <remarks><see cref="IRequireIdMint"/> を型引数の制約に使い、識別子生成への依存を型に残す</remarks>
public static class IdMint
{
    /// <summary>実行時に <see cref="IRequireIdMint.IdMint"/> から新しい識別子を取得する</summary>
    /// <typeparam name="TRequirements"><see cref="IIdMint"/> を提供する実行環境の型</typeparam>
    /// <typeparam name="TFailure">処理が使う想定内の失敗の型</typeparam>
    /// <returns>実行するまで識別子を生成しない <c>Effect</c></returns>
    public static Effect<TRequirements, TFailure, SequentialId> Mint<TRequirements, TFailure>()
        where TRequirements : IRequireIdMint =>
        new EffectContext<TRequirements, TFailure>().Access(
            requirements => new EffectContext<NoRequirements, TFailure>().Succeed(requirements.IdMint.Mint()));
}
