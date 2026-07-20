namespace EffectSystem.Domain;

/// <summary>効果の記述を解釈して終了状態を返す実行点</summary>
/// <remarks>composition の境界でのみ用い・記述を host の async と取り消しの上で走らせる効果システムの唯一の実行点</remarks>
/// <typeparam name="TRequirements">この runtime が満たす要求能力</typeparam>
/// <param name="requirements">効果に与える要求能力の実装</param>
public sealed class EffectRuntime<TRequirements>(TRequirements requirements)
    where TRequirements : IEffectRequirements
{
    /// <summary>効果の記述の実行と終了状態の取得</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">成功の値の型</typeparam>
    /// <param name="effect">実行する効果の記述</param>
    /// <param name="cancellationToken">計算全体へ伝播させる取り消しの合図</param>
    /// <returns>送出された <see cref="OperationCanceledException"/> を取り消しに・その他の例外を欠陥に写した成功か想定内の失敗か欠陥か取り消しの終了状態</returns>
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
