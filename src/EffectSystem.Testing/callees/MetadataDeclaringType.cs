namespace EffectSystem.Testing.Callees;

/// <summary>metadata 宣言型の正規化情報</summary>
/// <param name="Assembly">宣言 assembly 名</param>
/// <param name="Canonical">namespace と nested 名を含む metadata 正規形</param>
/// <param name="Namespace">top-level 宣言型の namespace</param>
/// <param name="Unresolved">解決不能を表す印</param>
internal readonly record struct MetadataDeclaringType(
    string Assembly,
    string Canonical,
    string Namespace,
    bool Unresolved = false
);
