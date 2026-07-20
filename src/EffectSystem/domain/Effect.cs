namespace EffectSystem.Domain;

/// <summary>要求する依存と想定内の失敗と成功の値を型に現す遅延した効果の記述</summary>
/// <remarks>生成では走らず記述だけを保持し runtime の境界でのみ解釈される副作用つきの計算</remarks>
/// <typeparam name="TRequirements">この計算が環境から読む要求能力</typeparam>
/// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
/// <typeparam name="TValue">成功したときに返す値の型</typeparam>
public readonly struct Effect<TRequirements, TFailure, TValue>
    where TRequirements : IEffectRequirements
{
    /// <summary>効果の記述を終了状態へ解釈する遅延実行関数</summary>
    private readonly Func<TRequirements, CancellationToken, ValueTask<EffectExit<TFailure, TValue>>>? _run;

    /// <summary>遅延実行関数を保持する効果の構築</summary>
    /// <param name="run">効果の記述を解釈する遅延実行関数</param>
    internal Effect(Func<TRequirements, CancellationToken, ValueTask<EffectExit<TFailure, TValue>>> run) =>
        _run = run;

    /// <summary>与えられた環境での効果の解釈</summary>
    /// <param name="requirements">効果に与える要求能力の実装</param>
    /// <param name="cancellationToken">効果へ伝播させる取り消しの合図</param>
    /// <returns>解釈した効果の終了状態</returns>
    internal ValueTask<EffectExit<TFailure, TValue>> Run(
        TRequirements requirements,
        CancellationToken cancellationToken) =>
        RequireRun()(requirements, cancellationToken);

    /// <summary>未構築値を拒否する遅延実行関数の取得</summary>
    /// <returns>構築時に保持した遅延実行関数</returns>
    /// <exception cref="InvalidOperationException">生成関数で構築されていない効果を操作した場合</exception>
    internal Func<TRequirements, CancellationToken, ValueTask<EffectExit<TFailure, TValue>>> RequireRun() =>
        _run ?? throw NotConstructed();

    /// <summary>未構築値の使用を拒否する例外の生成</summary>
    /// <returns>未構築値の使用を示す例外</returns>
    private static InvalidOperationException NotConstructed() =>
        new("default(Effect) は実行できない。効果の生成には EffectContext の生成関数を用いる。");
}
