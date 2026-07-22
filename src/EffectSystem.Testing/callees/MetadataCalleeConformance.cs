using System.Reflection.PortableExecutable;

namespace EffectSystem.Testing.Callees;

/// <summary>閉世界台帳への metadata callee 適合判定</summary>
public static class MetadataCalleeConformance
{
    /// <summary>閉世界台帳に対する出荷 artifact 違反の列挙</summary>
    /// <param name="scan">artifact 走査指定</param>
    /// <param name="ledger">外部 metadata callee の許可台帳</param>
    /// <returns>安定化した適合違反</returns>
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

    /// <summary>walker の完全性違反</summary>
    /// <returns>安定化した opcode 違反</returns>
    public static IReadOnlyList<string> WalkerCompletenessViolations() =>
        MetadataMemberTokenOpcodePolicy.CompletenessViolations();

    /// <summary>台帳区分の整合性違反</summary>
    /// <param name="ledger">検査する閉世界台帳</param>
    /// <returns>安定化した台帳違反</returns>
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
    /// <param name="ledger">外部 metadata callee の許可台帳</param>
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
    /// <param name="ledger">検査する閉世界台帳</param>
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
