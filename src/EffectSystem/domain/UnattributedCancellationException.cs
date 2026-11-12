namespace EffectSystem.Domain;

/// <summary>親の取り消しにも期限超過にも帰属しない中断を表す欠陥</summary>
/// <remarks>送出された取り消し例外を <see cref="Exception.InnerException"/> に保持する診断情報</remarks>
public sealed class UnattributedCancellationException : Exception
{
    /// <summary>実行境界が帰属できなかった取り消しの記録</summary>
    /// <param name="cancellation">終了値だけの取り消しでは null となる元の送出例外</param>
    internal UnattributedCancellationException(OperationCanceledException? cancellation)
        : base("取り消しの原因を実行境界へ帰属できない。", cancellation)
    {
    }
}
