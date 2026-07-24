using System.Reflection.PortableExecutable;

namespace EffectSystem.Testing.Callees;

/// <summary>コンパイル済みアセンブリの呼び出し先を、明示した許可リストと照合する</summary>
public static class MetadataCalleeConformance
{
    /// <summary>指定されたPEファイルのメソッド本体を読み、許可されていない外部メンバー呼び出しを列挙する</summary>
    /// <remarks>
    /// Domain、Application、追加指定した名前空間にある型のILだけを検査する。
    /// 参照先アセンブリのメソッド本体や実行時にリフレクションで選ばれる呼び出し先は追跡しない。
    /// 読み取れないPE、未対応のメンバートークン命令、検査対象外のアセンブリ名も違反として返す。
    /// </remarks>
    /// <param name="scan">検査するPEファイル、アセンブリ名、名前空間を指定する設定</param>
    /// <param name="ledger">外部の名前空間、型、メンバーに対する許可リスト</param>
    /// <returns>呼び出し元と呼び出し先を含む違反。重複を除き、序数順で返す</returns>
    public static IReadOnlyList<string> Violations(
        MetadataCalleeScan scan,
        MetadataCalleeLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(ledger);

        var preflight = PreflightViolations(ledger);
        if (preflight.Length > 0)
            return preflight;

        var artifacts =
            new List<(string Path, FileStream Stream, PEReader Reader, string Assembly)>();
        try
        {
            var violations = MetadataCalleeArtifactLoader.Open(
                scan,
                artifacts);
            if (violations.Count > 0)
                return Stable(violations);

            foreach (var artifact in artifacts)
            {
                violations.AddRange(
                    Violations(artifact.Reader, scan, ledger));
            }

            return Stable(violations);
        }
        finally
        {
            foreach (var artifact in artifacts)
            {
                artifact.Reader.Dispose();
                artifact.Stream.Dispose();
            }
        }
    }

    /// <summary>メンバートークンを持つIL命令が、検査規則にすべて分類されているか確認する</summary>
    /// <returns>未分類または誤分類のIL命令。重複を除き、序数順で返す</returns>
    public static IReadOnlyList<string> WalkerCompletenessViolations() =>
        MetadataMemberTokenOpcodePolicy.CompletenessViolations();

    /// <summary>許可リストの区分が重複せず、メンバーキーが対応する型へ属しているか確認する</summary>
    /// <param name="ledger">区分間の重複とメンバーキーを検査する許可リスト</param>
    /// <returns>許可区分の重複、不正なメンバーキー、未登録の型に属するキー。重複を除き、序数順で返す</returns>
    public static IReadOnlyList<string> LedgerConsistencyViolations(
        MetadataCalleeLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        return MetadataCalleeLedgerConsistency.Violations(ledger);
    }

    /// <summary>既存 PE reader の適合違反の列挙</summary>
    /// <remarks>reader の所有権を呼び出し側に残す規則</remarks>
    /// <param name="peReader">呼び出し側が所有する PE reader</param>
    /// <param name="scan">metadata 走査指定</param>
    /// <param name="ledger">外部の名前空間、型、メンバーに対する許可リスト</param>
    /// <returns>安定化した適合違反</returns>
    internal static IReadOnlyList<string> Violations(
        PEReader peReader,
        MetadataCalleeScan scan,
        MetadataCalleeLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(peReader);
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(ledger);

        var preflight = PreflightViolations(ledger);
        if (preflight.Length > 0)
            return preflight;

        try
        {
            var violations = MetadataCalleeWalker.Walk(peReader, scan)
                .Where(callee =>
                    callee.DecodeFailure is not null ||
                    !MetadataCalleeAllowance.IsAllowed(
                        callee,
                        scan,
                        ledger))
                .Select(callee => callee.Display);
            return Stable(violations);
        }
        catch (Exception exception)
        {
            return
            [
                MetadataCallee.Failure(
                    "!!assembly::<walk>",
                    $"assembly walk 不能 ({exception.GetType().Name})").Display,
            ];
        }
    }

    /// <summary>走査前違反の列挙</summary>
    /// <param name="ledger">検査する外部メンバーの許可リスト</param>
    /// <returns>安定化した走査前違反</returns>
    private static string[] PreflightViolations(
        MetadataCalleeLedger ledger) =>
        Stable(
            WalkerCompletenessViolations()
                .Concat(LedgerConsistencyViolations(ledger)));

    /// <summary>違反文字列の安定化</summary>
    /// <param name="values">安定化する違反文字列</param>
    /// <returns>重複を除いた序数順の違反</returns>
    private static string[] Stable(IEnumerable<string> values) =>
        values.Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
}
