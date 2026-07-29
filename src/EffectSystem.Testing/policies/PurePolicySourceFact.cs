using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Policies;

/// <summary>比較や値変換に関する宣言または参照箇所</summary>
/// <param name="Key">アセンブリ名を含む許可キー</param>
/// <param name="Display">source 位置を含む違反表示</param>
/// <param name="Symbol">同一宣言への複数参照を束ねる symbol identity</param>
internal sealed record PurePolicySourceFact(
    string Key,
    string Display,
    ISymbol Symbol);
