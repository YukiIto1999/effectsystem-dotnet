using EffectSystem.Testing.Scanning;

namespace EffectSystem.Testing.Reflection;

/// <summary>副作用を許可しない名前空間で、リフレクションによる動的な実行が使われていないか検査する</summary>
public static class ReflectionTerminationConformance
{
    /// <summary>ソースコードからリフレクションによるメンバー実行と <c>dynamic</c> 操作を検出する</summary>
    /// <remarks>
    /// <see cref="PureCoreSourceScan.SourceRoots"/> のうち、Domain、Application、追加指定した名前空間だけを検査する。
    /// メタデータの取得、デリゲートやinvokerの作成、関数ポインターの作成、参照先アセンブリのメソッド本体は検査しない。
    /// </remarks>
    /// <param name="scan">ソースファイル、参照アセンブリ、検査対象の名前空間を指定する設定</param>
    /// <returns>ファイルと行番号を含む違反。重複を除き、序数順で返す</returns>
    public static IReadOnlyList<string> Violations(PureCoreSourceScan scan)
    {
        ArgumentNullException.ThrowIfNull(scan);

        var source = PureCoreSourceCompilation.Create(scan);
        return PureCoreSourceViolation.StableDisplays(
            ReflectionTerminationScanner.Scan(source, scan));
    }
}
