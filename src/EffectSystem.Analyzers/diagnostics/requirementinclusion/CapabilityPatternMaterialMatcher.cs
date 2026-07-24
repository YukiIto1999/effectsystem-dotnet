using Microsoft.CodeAnalysis;
using static EffectSystem.Analyzers.Facts.CapabilityMaterialFacts;
using static EffectSystem.Analyzers.Facts.EffectDelegateFacts;
using static EffectSystem.Analyzers.Facts.StorageMutability.StorageMutabilityFacts;

namespace EffectSystem.Analyzers.Diagnostics.RequirementInclusion;

/// <summary>依存関係を提供する値の宣言を含むパターンを判定する</summary>
internal static class CapabilityPatternMaterialMatcher
{
    /// <summary>パターンが依存関係を提供する値の宣言を含むかを判定する</summary>
    /// <param name="operation">検査する pattern operation</param>
    /// <returns>依存関係を提供する値を新しく宣言する場合は <c>true</c></returns>
    internal static bool ContainsDeclaredMaterial(IOperation operation)
    {
        if (DeclaredPatternLocal(operation) is { } local &&
            IsCapabilityMaterialType(local.Type) &&
            !IsSanctionedCapabilityMaterial(local, local.Type))
        {
            return true;
        }

        return operation.ChildOperations.Any(ContainsDeclaredMaterial);
    }
}
