using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.RequirementType;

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

    /// <summary>依存関係を提供するインターフェースを型が含むかを判定する</summary>
    /// <param name="type">判定する型</param>
    /// <param name="classifier">compilation 固有の契約 classifier</param>
    /// <returns>依存関係を提供するインターフェースを含む場合は <c>true</c></returns>
    internal static bool IsCapabilityContract(
        ITypeSymbol type,
        InterfaceContractClassifier classifier) =>
        classifier.IsCapabilityContract(type);

    /// <summary>依存関係型が、指定されたインターフェースを静的に提供するかを判定する</summary>
    /// <param name="source">依存関係を提供する型</param>
    /// <param name="target">提供される必要があるインターフェース</param>
    /// <returns>型自身、ジェネリック制約、実装インターフェースのいずれかが一致する場合は <c>true</c></returns>
    internal static bool StaticallyIncludesRequirement(
        ITypeSymbol source,
        ITypeSymbol target) =>
        RequirementInclusionFacts.StaticallyIncludesRequirement(
            source,
            target);

    /// <summary>探索済みの型を除外しながら、必要な依存関係を静的に提供するか判定する</summary>
    /// <param name="source">依存関係を提供する型</param>
    /// <param name="target">提供される必要があるインターフェース</param>
    /// <param name="visited">探索済み型の集合</param>
    /// <returns>型自身、ジェネリック制約、実装インターフェースのいずれかが一致する場合は <c>true</c></returns>
    internal static bool StaticallyIncludesRequirement(
        ITypeSymbol source,
        ITypeSymbol target,
        HashSet<ITypeSymbol> visited) =>
        RequirementInclusionFacts.StaticallyIncludesRequirement(
            source,
            target,
            visited);

    /// <summary>内側の処理だけが要求している依存関係があるかを判定する</summary>
    /// <param name="inner">内側の要求能力型</param>
    /// <param name="outer">外側の要求能力型</param>
    /// <returns><paramref name="outer"/> が提供しない依存関係を <paramref name="inner"/> が要求する場合は <c>true</c></returns>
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
