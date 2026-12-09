namespace EffectSystem.Domain;

/// <summary>実行に必要な依存関係、想定内の失敗、成功値を型で表す遅延処理</summary>
/// <remarks>構築や合成では処理を実行せず、<see cref="EffectRuntime{TRequirements}"/> に渡された時点での実行</remarks>
/// <typeparam name="TRequirements">実行に必要な依存関係を提供する型</typeparam>
/// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
/// <typeparam name="TValue">成功したときに返す値の型</typeparam>
public readonly struct Effect<TRequirements, TFailure, TValue>
    where TRequirements : IEffectRequirements
{
    /// <summary>実行文脈を受け取る遅延処理</summary>
    private readonly Func<
        TRequirements,
        Deadline,
        CancellationToken,
        ValueTask<EffectExit<TFailure, TValue>>
    >? _run;

    /// <summary>実行時に呼び出す関数の保持</summary>
    /// <param name="run">絶対期限を下流へ渡す遅延処理</param>
    internal Effect(
        Func<
            TRequirements,
            Deadline,
            CancellationToken,
            ValueTask<EffectExit<TFailure, TValue>>
        > run
    ) => _run = run;

    /// <summary>指定された依存関係を使った処理の実行</summary>
    /// <param name="requirements">処理に渡す依存関係</param>
    /// <param name="deadline">境界で確定した絶対期限</param>
    /// <param name="cancellationToken">処理に渡す <c>CancellationToken</c></param>
    /// <returns>成功、想定内の失敗、予期しない例外、キャンセルのいずれかを表す実行結果。実行前に通知された取り消しは、その token の取り消し例外を運ぶ取り消し</returns>
    /// <exception cref="UninitializedEffectException">実行関数を持たない未初期化の効果</exception>
    internal ValueTask<EffectExit<TFailure, TValue>> Run(
        TRequirements requirements,
        Deadline deadline,
        CancellationToken cancellationToken
    )
    {
        var run = RequireRun();
        return cancellationToken.IsCancellationRequested
            ? new ValueTask<EffectExit<TFailure, TValue>>(
                EffectCancellation.Requested<TFailure, TValue>(cancellationToken)
            )
            : run(requirements, deadline, cancellationToken);
    }

    /// <summary>構築時に設定された実行関数の取得</summary>
    /// <returns>構築時に設定された実行関数</returns>
    /// <exception cref="UninitializedEffectException"><c>default(Effect)</c> など、実行関数が設定されていない値を操作した場合</exception>
    internal Func<
        TRequirements,
        Deadline,
        CancellationToken,
        ValueTask<EffectExit<TFailure, TValue>>
    > RequireRun() => _run ?? throw new UninitializedEffectException();
}
