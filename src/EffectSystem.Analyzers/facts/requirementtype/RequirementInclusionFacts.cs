using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.RequirementType;

/// <summary>依存関係型が必要なインターフェースを提供するかを判定する</summary>
internal static class RequirementInclusionFacts
{
    /// <summary>依存関係型が、指定されたインターフェースを静的に提供するかを判定する</summary>
    /// <param name="source">依存関係を提供する型</param>
    /// <param name="target">提供される必要があるインターフェース</param>
    /// <returns>型自身、ジェネリック制約、実装インターフェースのいずれかが一致する場合は <c>true</c></returns>
    internal static bool StaticallyIncludesRequirement(
        ITypeSymbol source,
        ITypeSymbol target) =>
        StaticallyIncludesRequirement(
            source,
            target,
            new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    /// <summary>探索済みの型を除外しながら、必要な依存関係を静的に提供するか判定する</summary>
    /// <param name="source">依存関係を提供する型</param>
    /// <param name="target">提供される必要があるインターフェース</param>
    /// <param name="visited">探索済み型の集合</param>
    /// <returns>型自身、ジェネリック制約、実装インターフェースのいずれかが一致する場合は <c>true</c></returns>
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

    /// <summary>内側の処理だけが要求している依存関係があるかを判定する</summary>
    /// <param name="inner">内側の要求能力型</param>
    /// <param name="outer">外側の要求能力型</param>
    /// <returns><paramref name="outer"/> が提供しない依存関係を <paramref name="inner"/> が要求する場合は <c>true</c></returns>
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
