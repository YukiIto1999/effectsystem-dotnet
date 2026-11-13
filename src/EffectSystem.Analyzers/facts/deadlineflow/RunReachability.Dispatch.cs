using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>compiler が選んだ member の呼出し先を受信側の型で確定する Run 非到達の判定</summary>
internal sealed partial class RunReachability
{
    /// <summary>compiler が選んだ interface か型の member の呼出し先が受信側の型で確定し Run へ到達しないことの判定</summary>
    /// <param name="receiver">呼び出される値の静的な型か確定した実行時の型</param>
    /// <param name="exact">値の実行時の型が <paramref name="receiver"/> に確定している真偽</param>
    /// <param name="member">compiler が選んだ interface か型の method</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <param name="target">確定できなければ <c>null</c> となる実行時に呼ばれる method</param>
    /// <returns>実行時の呼出し先を確定して Run への非到達を証明できた場合に true</returns>
    /// <remarks>
    /// 非 virtual の member を静的に束縛する呼出し先
    /// virtual の member を型が確定した受信側で最も派生した override へ解決する呼出し先
    /// </remarks>
    private bool IsMemberCallRunFree(
        ITypeSymbol receiver,
        bool exact,
        IMethodSymbol member,
        HashSet<ISymbol> visited,
        out IMethodSymbol? target
    )
    {
        target = null;
        if (member.ContainingType.TypeKind == TypeKind.Interface)
        {
            target = InterfaceImplementation(receiver, exact, member);
            return target is not null && IsMethodRunFree(target, visited);
        }

        var determined = DeterminedType(receiver, exact);
        if (!DeadlineOperationFacts.IsDispatched(member))
        {
            target = member;
            return (
                    determined is not null
                    || !FrameworkAssemblies.IsFramework(member.ContainingAssembly)
                ) && IsMethodRunFree(member, visited);
        }

        if (determined is null || OverrideTarget(determined, member) is not { } overridden)
            return false;

        target = overridden;
        return !InheritsFrameworkImplementation(determined, overridden)
            && IsTargetRunFree(overridden, false, visited);
    }

    /// <summary>実行時の型が確定した受信側の型</summary>
    /// <param name="receiver">呼び出される値の静的な型</param>
    /// <param name="exact">値の実行時の型が <paramref name="receiver"/> に確定している真偽</param>
    /// <returns>確定した class か struct の型で sealed でも値型でも確定もしない型では <c>null</c></returns>
    private static INamedTypeSymbol? DeterminedType(ITypeSymbol receiver, bool exact) =>
        receiver is INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } named
        && (exact || named.IsSealed || named.IsValueType)
            ? named
            : null;

    /// <summary>型が確定した受信側で virtual の member が実行時に呼ぶ実装</summary>
    /// <param name="receiver">実行時の型が確定した受信側の型</param>
    /// <param name="member">compiler が選んだ virtual か abstract か override の method</param>
    /// <returns>受信側の型から基底へ辿って最初に見つかる <paramref name="member"/> の override で実装を持たなければ <c>null</c></returns>
    private static IMethodSymbol? OverrideTarget(INamedTypeSymbol receiver, IMethodSymbol member)
    {
        for (var type = receiver; type is not null; type = type.BaseType)
        {
            var target = type.GetMembers(member.Name)
                .OfType<IMethodSymbol>()
                .FirstOrDefault(candidate => Overrides(candidate, member));
            if (target is not null)
                return target.IsAbstract ? null : target;
        }

        return null;
    }

    /// <summary>method が override の連鎖で別の method を実装する判定</summary>
    /// <param name="candidate">判定する method</param>
    /// <param name="member">override される側の method</param>
    /// <returns><paramref name="candidate"/> 自身か override の連鎖のいずれかが <paramref name="member"/> なら true</returns>
    private static bool Overrides(IMethodSymbol candidate, IMethodSymbol member)
    {
        for (var current = candidate; current is not null; current = current.OverriddenMethod)
        {
            if (
                SymbolEqualityComparer.Default.Equals(
                    current.OriginalDefinition,
                    member.OriginalDefinition
                )
            )
                return true;
        }

        return false;
    }
}
