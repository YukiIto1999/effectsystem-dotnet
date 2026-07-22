using EffectSystem.Testing.Scanning;

namespace EffectSystem.Testing.Delegates;

/// <summary>delegate 台帳の適合判定</summary>
public static class DelegateLedgerConformance
{
    /// <summary>宣言台帳違反の固定文</summary>
    private const string DeclarationMessage =
        "純粋核の非 Effect 返し delegate 宣言を明示台帳と一致させること。";

    /// <summary>use-site 台帳違反の固定文</summary>
    private const string UseSiteMessage =
        "純粋核が参照する宣言面走査外の値返し delegate seam を use-site 台帳と一致させること。";

    /// <summary>非 Effect 返し delegate 宣言の台帳違反列挙</summary>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <param name="allowedDeclarationKeys"><c>Kind::ContainingType::Member`Arity(ParameterCount)[::Name]</c> 形式の許可 key</param>
    /// <returns>台帳外宣言と未使用台帳を安定化した違反</returns>
    public static IReadOnlyList<string> DeclarationViolations(
        PureCoreSourceScan scan,
        IEnumerable<string> allowedDeclarationKeys)
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(allowedDeclarationKeys);

        var source = PureCoreSourceCompilation.Create(scan);
        var declarations = DelegateDeclarationScanner.Scan(source, scan);
        var allowed = allowedDeclarationKeys.ToHashSet(StringComparer.Ordinal);
        var violations = declarations
            .Where(declaration => !allowed.Contains(declaration.Key))
            .Select(declaration => $"{DeclarationMessage}台帳外: {declaration.Display}")
            .ToList();
        violations.AddRange(allowed
            .Except(declarations.Select(declaration => declaration.Key), StringComparer.Ordinal)
            .Select(key => $"{DeclarationMessage}未使用台帳: {key}"));
        return Stable(violations);
    }

    /// <summary>走査外の値返し delegate 参照の台帳違反列挙</summary>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <param name="allowedUseSiteJustifications"><c>Kind::ContainingType::Member`Arity(ParameterCount)[::Name]</c> 形式の許可 key ごとの review 根拠</param>
    /// <returns>台帳外参照と未使用台帳を安定化した違反</returns>
    public static IReadOnlyList<string> UseSiteViolations(
        PureCoreSourceScan scan,
        IReadOnlyDictionary<string, string> allowedUseSiteJustifications)
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(allowedUseSiteJustifications);

        var source = PureCoreSourceCompilation.Create(scan);
        var useSites = DelegateUseSiteScanner.Scan(source, scan)
            .DistinctBy(useSite => useSite.Key)
            .ToArray();
        var allowed = allowedUseSiteJustifications.Keys.ToHashSet(StringComparer.Ordinal);
        var violations = useSites
            .Where(useSite => !allowed.Contains(useSite.Key))
            .Select(useSite => $"{UseSiteMessage}台帳外: {useSite.Display}")
            .ToList();
        violations.AddRange(allowed
            .Except(useSites.Select(useSite => useSite.Key), StringComparer.Ordinal)
            .Select(key => $"{UseSiteMessage}未使用台帳: {key}"));
        return Stable(violations);
    }

    /// <summary>違反文字列の序数順安定化</summary>
    /// <param name="violations">安定化する違反文字列</param>
    /// <returns>重複を除いた序数順の違反文字列</returns>
    private static string[] Stable(IEnumerable<string> violations) =>
        violations
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
}
