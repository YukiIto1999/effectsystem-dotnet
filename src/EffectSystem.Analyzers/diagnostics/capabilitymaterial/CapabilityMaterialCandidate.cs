using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Diagnostics.CapabilityMaterial;

/// <summary>純粋核に置かれた能力 material の宣言候補</summary>
/// <param name="Symbol">宣言された symbol</param>
/// <param name="Type">宣言された能力 material 型</param>
/// <param name="Location">宣言名の位置</param>
/// <param name="DeclarationKind">宣言の種類</param>
/// <param name="Initializer">宣言の由来値</param>
/// <param name="RequireCompatibleSource">由来値の静的型に互換性を求める真偽</param>
internal sealed record CapabilityMaterialCandidate(
    ISymbol Symbol,
    ITypeSymbol Type,
    Location Location,
    string DeclarationKind,
    IOperation? Initializer,
    bool RequireCompatibleSource = true);
