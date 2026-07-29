using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Policies;

/// <summary>純粋方針の宣言または use-site 台帳 fact</summary>
/// <param name="Key">assembly identity を含む台帳 key</param>
/// <param name="Display">source 位置を含む違反表示</param>
/// <param name="Symbol">同一宣言への複数参照を束ねる symbol identity</param>
internal sealed record PurePolicySourceFact(
    string Key,
    string Display,
    ISymbol Symbol);
