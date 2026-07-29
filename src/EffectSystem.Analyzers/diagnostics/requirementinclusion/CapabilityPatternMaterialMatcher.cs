using EffectSystem.Analyzers.Facts.RequirementType;
using Microsoft.CodeAnalysis;
using static EffectSystem.Analyzers.Facts.CapabilityMaterialFacts;
using static EffectSystem.Analyzers.Facts.EffectDelegateFacts;
using static EffectSystem.Analyzers.Facts.StorageMutability.StorageMutabilityFacts;

namespace EffectSystem.Analyzers.Diagnostics.RequirementInclusion;

/// <summary>能力実体宣言を含むパターンの照合器</summary>
internal static class CapabilityPatternMaterialMatcher
{
    /// <summary>パターンが依存関係を提供する値の宣言を含むかを判定する</summary>
    /// <param name="operation">検査する pattern operation</param>
    /// <param name="classifier">compilation 固有の契約 classifier</param>
    /// <returns>依存関係を提供する値を新しく宣言する場合は <c>true</c></returns>
    internal static bool ContainsDeclaredMaterial(
        IOperation operation,
        InterfaceContractClassifier classifier)
    {
        if (DeclaredPatternLocal(operation) is { } local &&
            IsCapabilityMaterialType(local.Type, classifier) &&
            !IsSanctionedCapabilityMaterial(
                local,
                local.Type,
                classifier))
        {
            return true;
        }

        return operation.ChildOperations.Any(
            child => ContainsDeclaredMaterial(
                child,
                classifier));
    }
}
