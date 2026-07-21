using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.RequirementTypes;

/// <summary>要求能力値の静的 member 面 facts</summary>
internal static class RequirementMemberSurfaceFacts
{
    /// <summary>全 object instance member 名の集合</summary>
    private static readonly ImmutableHashSet<string> ObjectInstanceMethods =
        ImmutableHashSet.Create(
            StringComparer.Ordinal,
            "Equals",
            "GetHashCode",
            "GetType",
            "ToString");

    /// <summary>要求能力 member 面の判定</summary>
    /// <param name="source">member 提供元の型</param>
    /// <param name="memberName">判定する member 名</param>
    /// <returns>member を提供するなら true</returns>
    internal static bool StaticallyProvidesMember(
        ITypeSymbol source,
        string memberName) =>
        ObjectInstanceMethods.Contains(memberName) ||
        StaticallyProvidesMember(
            source,
            memberName,
            new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    /// <summary>要求能力 member 面の再帰的判定</summary>
    /// <param name="source">member 提供元の型</param>
    /// <param name="memberName">判定する member 名</param>
    /// <param name="visited">探索済み型の集合</param>
    /// <returns>member を提供するなら true</returns>
    internal static bool StaticallyProvidesMember(
        ITypeSymbol source,
        string memberName,
        HashSet<ITypeSymbol> visited)
    {
        if (!visited.Add(source))
            return false;

        if (source is ITypeParameterSymbol parameter)
        {
            return parameter.ConstraintTypes.Any(
                constraint =>
                    StaticallyProvidesMember(
                        constraint,
                        memberName,
                        visited));
        }

        if (source is not INamedTypeSymbol named)
            return false;

        if (!named.GetMembers(memberName).IsEmpty)
            return true;

        foreach (var implemented in named.AllInterfaces)
        {
            if (!implemented.GetMembers(memberName).IsEmpty)
                return true;
        }

        return false;
    }
}
