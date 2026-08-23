using EffectSystem.Application;

namespace EffectSystem.Infrastructure;

/// <summary><see cref="DateTimeOffset.UtcNow"/> を使って現在時刻を取得する <see cref="IClock"/> の実装</summary>
public sealed class SystemClock : IClock
{
    /// <summary>システムクロックからの現在の協定世界時の取得</summary>
    /// <returns>現在の協定世界時</returns>
    public DateTimeOffset Now() => DateTimeOffset.UtcNow;
}
