using EffectSystem.Testing.Scanning;

namespace EffectSystem.Testing.Unsafe;

/// <summary>unsafe 終端規則の適合判定</summary>
public static class UnsafeTerminationConformance
{
    /// <summary>純粋核の unsafe 終端規則違反列挙</summary>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <returns>同一表示の重複を除いた序数順の違反表示</returns>
    public static IReadOnlyList<string> Violations(PureCoreSourceScan scan)
    {
        ArgumentNullException.ThrowIfNull(scan);

        var source = PureCoreSourceCompilation.Create(scan);
        return PureCoreSourceViolation.StableDisplays(
            UnsafeTerminationScanner.Scan(source, scan));
    }
}
