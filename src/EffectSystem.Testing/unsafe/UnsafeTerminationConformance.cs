using EffectSystem.Testing.Scanning;

namespace EffectSystem.Testing.Unsafe;

/// <summary>副作用を許可しない名前空間で、ポインターやネイティブ呼び出しなどの unsafe 機能が使われていないかの検査</summary>
public static class UnsafeTerminationConformance
{
    /// <summary>ソースコードからのポインター、関数ポインター、ネイティブ宣言、unsafe キーワードと関連 API の検出</summary>
    /// <remarks>
    /// <see cref="PureCoreSourceScan.SourceRoots"/> のうち、Domain、Application、追加指定した名前空間だけが検査対象。
    /// コンパイル済み IL と参照先アセンブリのメソッド本体は検査しない。
    /// </remarks>
    /// <param name="scan">ソースファイル、参照アセンブリ、検査対象の名前空間を指定する設定</param>
    /// <returns>ファイルと行番号を含む違反。重複を除いた序数順</returns>
    public static IReadOnlyList<string> Violations(PureCoreSourceScan scan)
    {
        ArgumentNullException.ThrowIfNull(scan);

        var source = PureCoreSourceCompilation.Create(scan);
        return PureCoreSourceViolation.StableDisplays(
            UnsafeTerminationScanner.Scan(source, scan));
    }
}
