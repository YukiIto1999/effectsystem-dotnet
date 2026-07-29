using EffectSystem.Testing.Scanning;
using TypeModeling.Testing.Closure;

namespace EffectSystem.Testing.Policies;

/// <summary>純粋方針の契約閉包と利用台帳の適合判定</summary>
public static class PurePolicyConformance
{
    private const string DeclarationMessage =
        "純粋核の policy と comparer 宣言を理由付き台帳と一致させること。";

    private const string UseSiteMessage =
        "純粋核が参照する走査外 policy と comparer seam を理由付き台帳と一致させること。";

    private const string AssemblyIdentityMessage =
        "純粋方針台帳には実 assembly identity が必要なため、" +
        "assemblyName を受け取る PureCoreSourceScan constructor を使うこと。";

    /// <summary>純粋方針 contract の solution 閉包と台帳への違反</summary>
    /// <param name="closure">ロード済みの solution 閉包</param>
    /// <param name="allowedContractJustifications">assembly 名を含む contract key ごとの review 根拠</param>
    /// <returns>台帳外契約、閉包外実装、未使用台帳を安定化した違反</returns>
    public static IReadOnlyList<string> ContractViolations(
        LoadedSolutionClosure closure,
        IReadOnlyDictionary<string, string> allowedContractJustifications)
    {
        ArgumentNullException.ThrowIfNull(closure);
        ArgumentNullException.ThrowIfNull(allowedContractJustifications);

        var scan = PurePolicyContractScanner.Scan(closure);
        var contractKeys = scan.Contracts
            .Select(contract => contract.Key)
            .ToHashSet(StringComparer.Ordinal);
        var allowedKeys = allowedContractJustifications.Keys
            .ToHashSet(StringComparer.Ordinal);
        var violations = scan.Violations
            .Concat(contractKeys
                .Except(allowedKeys, StringComparer.Ordinal)
                .Select(key =>
                    $"純粋方針 contract を明示台帳と一致させること。台帳外: {key}"))
            .Concat(allowedKeys
                .Except(contractKeys, StringComparer.Ordinal)
                .Where(scan.KnownTypeKeys.Contains)
                .Select(key =>
                    $"純粋方針 contract でない型を許可しないこと。過剰台帳: {key}"))
            .Concat(allowedKeys
                .Except(contractKeys, StringComparer.Ordinal)
                .Where(key => !scan.KnownTypeKeys.Contains(key))
                .Select(key =>
                    $"純粋方針 contract を明示台帳と一致させること。未使用台帳: {key}"))
            .Concat(allowedContractJustifications
                .Where(entry => string.IsNullOrWhiteSpace(entry.Value))
                .Select(entry =>
                    $"純粋方針 contract 台帳に review 根拠を記すこと。根拠なし: {entry.Key}"));
        return violations
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>policy と comparer 宣言の理由付き台帳違反</summary>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <param name="allowedDeclarationJustifications">assembly 名を含む宣言 key ごとの review 根拠</param>
    /// <returns>台帳外宣言、空理由、未使用台帳を安定化した違反</returns>
    public static IReadOnlyList<string> DeclarationViolations(
        PureCoreSourceScan scan,
        IReadOnlyDictionary<string, string> allowedDeclarationJustifications)
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(allowedDeclarationJustifications);
        if (!scan.HasExplicitAssemblyIdentity)
            return [AssemblyIdentityMessage];

        var source = PureCoreSourceCompilation.Create(scan);
        return PurePolicySourceLedger.Violations(
            PurePolicyDeclarationScanner.Scan(source, scan),
            allowedDeclarationJustifications,
            DeclarationMessage);
    }

    /// <summary>走査外 policy と comparer 参照の理由付き台帳違反</summary>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <param name="allowedUseSiteJustifications">assembly 名を含む use-site key ごとの review 根拠</param>
    /// <returns>台帳外参照、空理由、未使用台帳を安定化した違反</returns>
    public static IReadOnlyList<string> UseSiteViolations(
        PureCoreSourceScan scan,
        IReadOnlyDictionary<string, string> allowedUseSiteJustifications)
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(allowedUseSiteJustifications);
        if (!scan.HasExplicitAssemblyIdentity)
            return [AssemblyIdentityMessage];

        var source = PureCoreSourceCompilation.Create(scan);
        return PurePolicySourceLedger.Violations(
            PurePolicyUseSiteScanner.Scan(source, scan),
            allowedUseSiteJustifications,
            UseSiteMessage);
    }
}
