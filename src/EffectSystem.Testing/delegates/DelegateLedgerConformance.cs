using EffectSystem.Testing.Scanning;

namespace EffectSystem.Testing.Delegates;

/// <summary>副作用を許可しない名前空間にあるデリゲートの宣言と、検査対象ソース外のデリゲート参照の、許可リストとの照合</summary>
public static class DelegateLedgerConformance
{
    /// <summary>宣言の許可リスト違反に付けるメッセージ</summary>
    private const string DeclarationMessage =
        "純粋核の非 Effect 返し delegate 宣言を明示台帳と一致させること。";

    /// <summary>参照箇所の許可リスト違反に付けるメッセージ</summary>
    private const string UseSiteMessage =
        "純粋核が参照する宣言面走査外の値返し delegate seam を use-site 台帳と一致させること。";

    /// <summary><c>Effect</c> を返さないデリゲート型を含む宣言の、許可リストとの照合</summary>
    /// <remarks>
    /// Domain、Application、追加指定した名前空間のフィールド、ローカル変数、イベント、メソッド、デリゲート、パラメーター、プロパティ、パターンなどが検査対象。
    /// デリゲートの呼び出し内容と参照先アセンブリのメソッド本体は検査しない。
    /// </remarks>
    /// <param name="scan">ソースファイル、参照アセンブリ、検査対象の名前空間を指定する設定</param>
    /// <param name="allowedDeclarationKeys"><c>Kind::ContainingType::Member`Arity(ParameterCount)[::Name]</c> 形式で許可する宣言キー</param>
    /// <returns>許可リストにない宣言と、ソース内で使われていない許可キー。重複を除いた序数順</returns>
    public static IReadOnlyList<string> DeclarationViolations(
        PureCoreSourceScan scan,
        IEnumerable<string> allowedDeclarationKeys
    )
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
        violations.AddRange(
            allowed
                .Except(declarations.Select(declaration => declaration.Key), StringComparer.Ordinal)
                .Select(key => $"{DeclarationMessage}未使用台帳: {key}")
        );
        return Stable(violations);
    }

    /// <summary>検査対象ソースの外で宣言された、同期的に値を返すデリゲートの参照の、許可リストとの照合</summary>
    /// <remarks>
    /// <c>void</c>、<c>Task</c>、<c>ValueTask</c>、<c>Effect</c> を返すデリゲートは対象外。
    /// Domain、Application、追加指定した名前空間の参照箇所だけを検査し、<c>nameof</c> 内の参照、直接呼び出すメソッド名、参照先のメソッド本体は検査しない。
    /// 許可理由の文字列は検証せず、辞書のキーだけを照合に使用。
    /// </remarks>
    /// <param name="scan">ソースファイル、参照アセンブリ、検査対象の名前空間を指定する設定</param>
    /// <param name="allowedUseSiteJustifications"><c>Kind::ContainingType::Member`Arity(ParameterCount)[::Name]</c> 形式の参照先キーと許可理由</param>
    /// <returns>許可リストにない参照と、ソース内で使われていない許可キー。重複を除いた序数順</returns>
    public static IReadOnlyList<string> UseSiteViolations(
        PureCoreSourceScan scan,
        IReadOnlyDictionary<string, string> allowedUseSiteJustifications
    )
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(allowedUseSiteJustifications);

        var source = PureCoreSourceCompilation.Create(scan);
        var useSites = DelegateUseSiteScanner
            .Scan(source, scan)
            .DistinctBy(useSite => useSite.Key)
            .ToArray();
        var allowed = allowedUseSiteJustifications.Keys.ToHashSet(StringComparer.Ordinal);
        var violations = useSites
            .Where(useSite => !allowed.Contains(useSite.Key))
            .Select(useSite => $"{UseSiteMessage}台帳外: {useSite.Display}")
            .ToList();
        violations.AddRange(
            allowed
                .Except(useSites.Select(useSite => useSite.Key), StringComparer.Ordinal)
                .Select(key => $"{UseSiteMessage}未使用台帳: {key}")
        );
        return Stable(violations);
    }

    /// <summary>違反文字列の序数順安定化</summary>
    /// <param name="violations">安定化する違反文字列</param>
    /// <returns>重複を除いた序数順の違反文字列</returns>
    private static string[] Stable(IEnumerable<string> violations) =>
        violations.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
}
