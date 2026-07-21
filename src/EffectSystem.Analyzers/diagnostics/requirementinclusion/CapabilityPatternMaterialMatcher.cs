using Microsoft.CodeAnalysis;
using static EffectSystem.Analyzers.Facts.CapabilityMaterialFacts;
using static EffectSystem.Analyzers.Facts.EffectDelegateFacts;
using static EffectSystem.Analyzers.Facts.StorageMutabilityFacts;

namespace EffectSystem.Analyzers.Diagnostics.RequirementInclusion;

/// <summary>能力実体宣言を含むパターンの照合器</summary>
internal static class CapabilityPatternMaterialMatcher
{
    /// <summary>pattern が能力 material の新規宣言を含むかの判定</summary>
    /// <param name="operation">検査する pattern operation</param>
    /// <returns>能力 material 宣言を含むなら true</returns>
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
