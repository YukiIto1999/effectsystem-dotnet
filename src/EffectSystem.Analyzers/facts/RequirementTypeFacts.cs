using System.Collections.Generic;
using System.Collections.Immutable;
using EffectSystem.Analyzers.Facts.RequirementTypes;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts;

/// <summary>要求能力型 facts の互換ファサード</summary>
internal static class RequirementTypeFacts
{
    /// <summary>要求能力 interface の判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns>要求能力 interface なら true</returns>
    internal static bool IsEffectRequirementsType(ITypeSymbol? type) =>
        EffectRequirementTypeFacts.IsEffectRequirementsType(type);

    /// <summary>要求能力値型の判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns>要求能力値型なら true</returns>
    internal static bool IsEffectRequirementsValueType(ITypeSymbol type) =>
        EffectRequirementTypeFacts.IsEffectRequirementsValueType(type);

    /// <summary>依存 interface の判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns>依存 interface を含む型なら true</returns>
    internal static bool IsDependencyInterface(ITypeSymbol type) =>
        DependencyInterfaceFacts.IsDependencyInterface(type);

    /// <summary>framework 値 interface の判定</summary>
    /// <param name="type">判定する interface 型</param>
    /// <returns>framework 値 interface なら true</returns>
    internal static bool IsFrameworkValueInterface(INamedTypeSymbol type) =>
        DependencyInterfaceFacts.IsFrameworkValueInterface(type);

    /// <summary>依存 interface 型引数の判定</summary>
    /// <param name="typeArguments">判定する型引数</param>
    /// <returns>依存 interface を含むなら true</returns>
    internal static bool ContainsDependencyInterface(
        ImmutableArray<ITypeSymbol> typeArguments) =>
        DependencyInterfaceFacts.ContainsDependencyInterface(typeArguments);

    /// <summary>要求能力の静的包含判定</summary>
    /// <param name="source">包含元の型</param>
    /// <param name="target">包含対象の型</param>
    /// <returns>静的に包含するなら true</returns>
    internal static bool StaticallyIncludesRequirement(
        ITypeSymbol source,
        ITypeSymbol target) =>
        RequirementInclusionFacts.StaticallyIncludesRequirement(
            source,
            target);

    /// <summary>要求能力の再帰的包含判定</summary>
    /// <param name="source">包含元の型</param>
    /// <param name="target">包含対象の型</param>
    /// <param name="visited">探索済み型の集合</param>
    /// <returns>静的に包含するなら true</returns>
    internal static bool StaticallyIncludesRequirement(
        ITypeSymbol source,
        ITypeSymbol target,
        HashSet<ITypeSymbol> visited) =>
        RequirementInclusionFacts.StaticallyIncludesRequirement(
            source,
            target,
            visited);

    /// <summary>未包含要求能力の判定</summary>
    /// <param name="inner">内側の要求能力型</param>
    /// <param name="outer">外側の要求能力型</param>
    /// <returns>未包含能力があれば true</returns>
    internal static bool HasUnincludedRequirements(
        ITypeSymbol inner,
        ITypeSymbol outer) =>
        RequirementInclusionFacts.HasUnincludedRequirements(inner, outer);

    /// <summary>要求能力 interface の収集</summary>
    /// <param name="source">収集元の型</param>
    /// <param name="capabilities">収集先の集合</param>
    /// <param name="visited">探索済み型の集合</param>
    internal static void CollectRequirementCapabilities(
        ITypeSymbol source,
        HashSet<ITypeSymbol> capabilities,
        HashSet<ITypeSymbol> visited) =>
        RequirementInclusionFacts.CollectRequirementCapabilities(
            source,
            capabilities,
            visited);

    /// <summary>要求能力 member 面の判定</summary>
    /// <param name="source">member 提供元の型</param>
    /// <param name="memberName">判定する member 名</param>
    /// <returns>member を提供するなら true</returns>
    internal static bool StaticallyProvidesMember(
        ITypeSymbol source,
        string memberName) =>
        RequirementMemberSurfaceFacts.StaticallyProvidesMember(
            source,
            memberName);

    /// <summary>要求能力 member 面の再帰的判定</summary>
    /// <param name="source">member 提供元の型</param>
    /// <param name="memberName">判定する member 名</param>
    /// <param name="visited">探索済み型の集合</param>
    /// <returns>member を提供するなら true</returns>
    internal static bool StaticallyProvidesMember(
        ITypeSymbol source,
        string memberName,
        HashSet<ITypeSymbol> visited) =>
        RequirementMemberSurfaceFacts.StaticallyProvidesMember(
            source,
            memberName,
            visited);
}
