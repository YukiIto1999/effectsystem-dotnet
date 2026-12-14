using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Policies;

/// <summary>比較や値変換に関するソースコード上の宣言または参照の、理由付きの許可リストとの照合</summary>
internal static class PurePolicySourceLedger
{
    internal static IReadOnlyList<string> Violations(
        IEnumerable<PurePolicySourceFact> facts,
        IReadOnlyDictionary<string, string> allowedJustifications,
        string message
    )
    {
        var uniqueFacts = facts
            .DistinctBy(fact => fact.Symbol, SymbolEqualityComparer.Default)
            .ToArray();
        var factKeys = uniqueFacts.Select(fact => fact.Key).ToHashSet(StringComparer.Ordinal);
        var allowedKeys = allowedJustifications.Keys.ToHashSet(StringComparer.Ordinal);
        var collisions = uniqueFacts
            .GroupBy(fact => fact.Key, StringComparer.Ordinal)
            .Where(group => group.Skip(1).Any())
            .Select(group => $"{message}key 衝突: {group.Key}");
        return uniqueFacts
            .Where(fact => !allowedKeys.Contains(fact.Key))
            .Select(fact => $"{message}台帳外: {fact.Display}")
            .Concat(collisions)
            .Concat(
                allowedKeys
                    .Except(factKeys, StringComparer.Ordinal)
                    .Select(key => $"{message}未使用台帳: {key}")
            )
            .Concat(
                allowedJustifications
                    .Where(entry => string.IsNullOrWhiteSpace(entry.Value))
                    .Select(entry => $"{message}根拠なし: {entry.Key}")
            )
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
    }
}
