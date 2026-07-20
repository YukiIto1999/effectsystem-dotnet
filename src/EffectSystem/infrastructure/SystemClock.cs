using EffectSystem.Application;

namespace EffectSystem.Infrastructure;

/// <summary>host の時計から現在時刻を取る <see cref="IClock"/> の adapter</summary>
/// <remarks>composition が配線で構築する唯一の時刻の供給点</remarks>
public sealed class SystemClock : IClock
{
    /// <summary>host の時計から取る協定世界時の現在時刻</summary>
    /// <returns>協定世界時で表した現在の時点</returns>
    public DateTimeOffset Now() => DateTimeOffset.UtcNow;
}
