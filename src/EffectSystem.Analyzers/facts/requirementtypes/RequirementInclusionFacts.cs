using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.RequirementTypes;

/// <summary>要求能力型の静的包含 facts</summary>
internal static class RequirementInclusionFacts
{
    /// <summary>要求能力の静的包含判定</summary>
    /// <param name="source">包含元の型</param>
    /// <param name="target">包含対象の型</param>
    /// <returns>静的に包含するなら true</returns>
    internal static bool StaticallyIncludesRequirement(
        ITypeSymbol source,
        ITypeSymbol target) =>
        StaticallyIncludesRequirement(
            source,
            target,
            new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    /// <summary>要求能力の再帰的包含判定</summary>
    /// <param name="source">包含元の型</param>
    /// <param name="target">包含対象の型</param>
    /// <param name="visited">探索済み型の集合</param>
    /// <returns>静的に包含するなら true</returns>
    internal static bool StaticallyIncludesRequirement(
        ITypeSymbol source,
        ITypeSymbol target,
        HashSet<ITypeSymbol> visited)
    {
        if (SymbolEqualityComparer.Default.Equals(source, target))
            return true;

        if (!visited.Add(source))
            return false;

        if (source is ITypeParameterSymbol parameter)
        {
            return parameter.ConstraintTypes.Any(
                constraint =>
                    StaticallyIncludesRequirement(
                        constraint,
                        target,
                        visited));
        }

        if (source is not INamedTypeSymbol named)
            return false;

        return named.AllInterfaces.Any(
            implemented =>
                SymbolEqualityComparer.Default.Equals(
                    implemented,
                    target));
    }

    /// <summary>未包含要求能力の判定</summary>
    /// <param name="inner">内側の要求能力型</param>
    /// <param name="outer">外側の要求能力型</param>
    /// <returns>未包含能力があれば true</returns>
    internal static bool HasUnincludedRequirements(
        ITypeSymbol inner,
        ITypeSymbol outer)
    {
        var capabilities =
            new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        CollectRequirementCapabilities(
            inner,
            capabilities,
            new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));
        return capabilities.Any(
            capability =>
                !StaticallyIncludesRequirement(outer, capability));
    }

    /// <summary>要求能力 interface の収集</summary>
    /// <param name="source">収集元の型</param>
    /// <param name="capabilities">収集先の集合</param>
    /// <param name="visited">探索済み型の集合</param>
    internal static void CollectRequirementCapabilities(
        ITypeSymbol source,
        HashSet<ITypeSymbol> capabilities,
        HashSet<ITypeSymbol> visited)
    {
        if (!visited.Add(source))
            return;

        if (EffectRequirementTypeFacts.IsEffectRequirementsType(source))
            capabilities.Add(source);

        if (source is ITypeParameterSymbol parameter)
        {
            foreach (var constraint in parameter.ConstraintTypes)
            {
                CollectRequirementCapabilities(
                    constraint,
                    capabilities,
                    visited);
            }

            return;
        }

        if (source is not INamedTypeSymbol named)
            return;

        foreach (var implemented in named.AllInterfaces.Where(
            EffectRequirementTypeFacts.IsEffectRequirementsType))
        {
            capabilities.Add(implemented);
        }
    }
}
