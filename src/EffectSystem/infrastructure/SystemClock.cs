using EffectSystem.Application;

namespace EffectSystem.Infrastructure;

/// <summary><see cref="DateTimeOffset.UtcNow"/> を使って現在時刻を取得する <see cref="IClock"/> の実装</summary>
public sealed class SystemClock : IClock
{
    /// <summary>システムクロックから現在の協定世界時を取得する</summary>
    /// <returns>現在の協定世界時</returns>
    public DateTimeOffset Now() => DateTimeOffset.UtcNow;
}
