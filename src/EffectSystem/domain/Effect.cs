namespace EffectSystem.Domain;

/// <summary>実行に必要な依存関係、想定内の失敗、成功値を型で表す遅延処理</summary>
/// <remarks>構築や合成では処理を実行せず、<see cref="EffectRuntime{TRequirements}"/> に渡された時点で実行する</remarks>
/// <typeparam name="TRequirements">実行に必要な依存関係を提供する型</typeparam>
/// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
/// <typeparam name="TValue">成功したときに返す値の型</typeparam>
public readonly struct Effect<TRequirements, TFailure, TValue>
    where TRequirements : IEffectRequirements
{
    /// <summary>依存関係と <c>CancellationToken</c> を受け取り、実行結果を返す関数</summary>
    private readonly Func<TRequirements, CancellationToken, ValueTask<EffectExit<TFailure, TValue>>>? _run;

    /// <summary>実行時に呼び出す関数を保持する</summary>
    /// <param name="run">依存関係と <c>CancellationToken</c> を受け取り、実行結果を返す関数</param>
    internal Effect(Func<TRequirements, CancellationToken, ValueTask<EffectExit<TFailure, TValue>>> run) =>
        _run = run;

    /// <summary>指定された依存関係を使って処理を実行する</summary>
    /// <param name="requirements">処理に渡す依存関係</param>
    /// <param name="cancellationToken">処理に渡す <c>CancellationToken</c></param>
    /// <returns>成功、想定内の失敗、予期しない例外、キャンセルのいずれかを表す実行結果</returns>
    internal ValueTask<EffectExit<TFailure, TValue>> Run(
        TRequirements requirements,
        CancellationToken cancellationToken) =>
        RequireRun()(requirements, cancellationToken);

    /// <summary>構築時に設定された実行関数を取得する</summary>
    /// <returns>構築時に設定された実行関数</returns>
    /// <exception cref="InvalidOperationException"><c>default(Effect)</c> など、実行関数が設定されていない値を操作した場合</exception>
    internal Func<TRequirements, CancellationToken, ValueTask<EffectExit<TFailure, TValue>>> RequireRun() =>
        _run ?? throw NotConstructed();

    /// <summary>実行関数が設定されていないことを示す例外を作る</summary>
    /// <returns>未構築の <c>Effect</c> が使われたことを示す例外</returns>
    private static InvalidOperationException NotConstructed() =>
        new("default(Effect) は実行できない。効果の生成には EffectContext の生成関数を用いる。");
}
