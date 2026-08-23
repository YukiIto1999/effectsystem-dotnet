namespace EffectSystem.Domain;

/// <summary>指定された依存関係を使った <c>Effect</c> の実行</summary>
/// <remarks><c>Effect</c> の構築や合成では処理を実行しない、アプリケーションの実行開始箇所で使う公開 API</remarks>
/// <typeparam name="TRequirements">実行する処理に必要な依存関係を提供する型</typeparam>
/// <param name="requirements">実行する <c>Effect</c> へ渡す依存関係</param>
public sealed class EffectRuntime<TRequirements>(TRequirements requirements)
    where TRequirements : IEffectRequirements
{
    /// <summary><c>Effect</c> の実行と結果の返却</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">成功の値の型</typeparam>
    /// <param name="effect">実行する <c>Effect</c></param>
    /// <param name="cancellationToken">処理へ渡す <c>CancellationToken</c></param>
    /// <returns>成功、想定内の失敗、予期しない例外、キャンセルのいずれかを表す結果</returns>
    /// <remarks><see cref="OperationCanceledException"/> はキャンセルへ、それ以外の未処理例外は <c>Defected</c> へ変換</remarks>
    public async ValueTask<EffectExit<TFailure, TValue>> Run<TFailure, TValue>(
        Effect<TRequirements, TFailure, TValue> effect,
        CancellationToken cancellationToken)
    {
        try
        {
            return await effect.Run(requirements, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return new EffectExit<TFailure, TValue>.Canceled();
        }
        catch (Exception exception)
        {
            return new EffectExit<TFailure, TValue>.Defected(exception);
        }
    }
}
