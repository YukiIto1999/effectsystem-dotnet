using EffectSystem.Testing.Scanning;
using TypeModeling.Testing.Closure;

namespace EffectSystem.Testing.Policies;

/// <summary>同期的な比較や値変換を表すインターフェースについての、実装範囲と明示した許可リストの検査</summary>
public static class PurePolicyConformance
{
    private const string DeclarationMessage =
        "純粋核の policy と comparer 宣言を理由付き台帳と一致させること。";

    private const string UseSiteMessage =
        "純粋核が参照する走査外 policy と comparer seam を理由付き台帳と一致させること。";

    private const string AssemblyIdentityMessage =
        "純粋方針台帳には実 assembly identity が必要なため、"
        + "assemblyName を受け取る PureCoreSourceScan constructor を使うこと。";

    /// <summary>読み込んだソリューション内の値変換インターフェース、派生インターフェース、実装型、friend assembly の検査</summary>
    /// <remarks>
    /// 対象は内部の Domain インターフェースで、同期的な値の入出力だけを公開し、値変換メソッドを持つもの。
    /// インターフェースと実装の宣言範囲を検査し、各メソッドの実装内容や IL の呼び出し先は検査しない。
    /// </remarks>
    /// <param name="closure">検査対象プロジェクトと推移的な ProjectReference を読み込んだソリューション</param>
    /// <param name="allowedContractJustifications"><c>Assembly::MetadataTypeName</c> 形式のインターフェースキーと、その許可理由</param>
    /// <returns>許可リストにないインターフェース、ソリューション外の friend assembly や実装、対象名前空間外の実装、空の理由、未使用のキー。重複を除いた序数順</returns>
    public static IReadOnlyList<string> ContractViolations(
        LoadedSolutionClosure closure,
        IReadOnlyDictionary<string, string> allowedContractJustifications
    )
    {
        ArgumentNullException.ThrowIfNull(closure);
        ArgumentNullException.ThrowIfNull(allowedContractJustifications);

        var scan = PurePolicyContractScanner.Scan(closure);
        var contractKeys = scan
            .Contracts.Select(contract => contract.Key)
            .ToHashSet(StringComparer.Ordinal);
        var allowedKeys = allowedContractJustifications.Keys.ToHashSet(StringComparer.Ordinal);
        var violations = scan
            .Violations.Concat(
                contractKeys
                    .Except(allowedKeys, StringComparer.Ordinal)
                    .Select(key => $"純粋方針 contract を明示台帳と一致させること。台帳外: {key}")
            )
            .Concat(
                allowedKeys
                    .Except(contractKeys, StringComparer.Ordinal)
                    .Where(scan.KnownTypeKeys.Contains)
                    .Select(key => $"純粋方針 contract でない型を許可しないこと。過剰台帳: {key}")
            )
            .Concat(
                allowedKeys
                    .Except(contractKeys, StringComparer.Ordinal)
                    .Where(key => !scan.KnownTypeKeys.Contains(key))
                    .Select(key =>
                        $"純粋方針 contract を明示台帳と一致させること。未使用台帳: {key}"
                    )
            )
            .Concat(
                allowedContractJustifications
                    .Where(entry => string.IsNullOrWhiteSpace(entry.Value))
                    .Select(entry =>
                        $"純粋方針 contract 台帳に review 根拠を記すこと。根拠なし: {entry.Key}"
                    )
            );
        return violations.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
    }

    /// <summary>ソースコード内で、比較や値変換を行う型を保持する宣言の、許可リストとの照合</summary>
    /// <remarks>Domain、Application、追加指定した名前空間の宣言が検査対象。参照先アセンブリの宣言とメソッド本体は検査しない</remarks>
    /// <param name="scan">ソースファイル、実際のアセンブリ名、参照アセンブリ、検査対象の名前空間を指定する設定</param>
    /// <param name="allowedDeclarationJustifications">アセンブリ名を含む宣言キーと、その許可理由</param>
    /// <returns>許可リストにない宣言、衝突したキー、空の理由、未使用のキー。重複を除いた序数順</returns>
    public static IReadOnlyList<string> DeclarationViolations(
        PureCoreSourceScan scan,
        IReadOnlyDictionary<string, string> allowedDeclarationJustifications
    )
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(allowedDeclarationJustifications);
        if (!scan.HasExplicitAssemblyIdentity)
            return [AssemblyIdentityMessage];

        var source = PureCoreSourceCompilation.Create(scan);
        return PurePolicySourceLedger.Violations(
            PurePolicyDeclarationScanner.Scan(source, scan),
            allowedDeclarationJustifications,
            DeclarationMessage
        );
    }

    /// <summary>検査対象ソースの外で宣言された比較や値変換の型を参照する箇所の、許可リストとの照合</summary>
    /// <remarks>Domain、Application、追加指定した名前空間の参照箇所が検査対象。参照先アセンブリのメソッド本体は検査しない</remarks>
    /// <param name="scan">ソースファイル、実際のアセンブリ名、参照アセンブリ、検査対象の名前空間を指定する設定</param>
    /// <param name="allowedUseSiteJustifications">アセンブリ名を含む参照先キーと、その許可理由</param>
    /// <returns>許可リストにない参照、衝突したキー、空の理由、未使用のキー。重複を除いた序数順</returns>
    public static IReadOnlyList<string> UseSiteViolations(
        PureCoreSourceScan scan,
        IReadOnlyDictionary<string, string> allowedUseSiteJustifications
    )
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(allowedUseSiteJustifications);
        if (!scan.HasExplicitAssemblyIdentity)
            return [AssemblyIdentityMessage];

        var source = PureCoreSourceCompilation.Create(scan);
        return PurePolicySourceLedger.Violations(
            PurePolicyUseSiteScanner.Scan(source, scan),
            allowedUseSiteJustifications,
            UseSiteMessage
        );
    }
}
