using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>using と foreach が暗黙に起動する解放の到達判定</summary>
internal sealed partial class RunReachability
{
    /// <summary>using が起動する解放が Run へ到達しないことの判定</summary>
    /// <param name="resources">解放する資源を宣言した operation か資源の式</param>
    /// <param name="asynchronous">await using の真偽</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>全ての資源の解放を証明できた場合に true</returns>
    private bool IsDisposalRunFree(
        IOperation resources,
        bool asynchronous,
        HashSet<ISymbol> visited
    ) =>
        ResourceReceivers(resources)
            .All(receiver =>
                receiver.Type is { } type and not IDynamicTypeSymbol
                && IsResourceDisposalRunFree(type, receiver.Exact, asynchronous, visited)
            );

    /// <summary>資源の型に対して compiler が選ぶ解放が Run へ到達しないことの判定</summary>
    /// <param name="resource">資源の型</param>
    /// <param name="exact">資源の実行時の型が <paramref name="resource"/> に確定している真偽</param>
    /// <param name="asynchronous">非同期の解放の真偽</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>ref struct の解放 pattern か実装する interface の解放を証明できた場合に true</returns>
    private bool IsResourceDisposalRunFree(
        ITypeSymbol resource,
        bool exact,
        bool asynchronous,
        HashSet<ISymbol> visited
    )
    {
        if (resource.IsRefLikeType)
        {
            var candidates = PatternDisposals(resource, asynchronous).ToList();
            return candidates.Count > 0
                && candidates.All(candidate => IsDisposeRunFree(candidate, asynchronous, visited));
        }

        return FrameworkInterfaces.Disposal(resource, asynchronous) is { } disposal
            && IsDisposeThroughInterfaceRunFree(resource, exact, disposal, asynchronous, visited);
    }

    /// <summary>foreach が列挙子に対して compiler が選ぶ解放が Run へ到達しないことの判定</summary>
    /// <param name="enumerator">GetEnumerator が返す列挙子の型</param>
    /// <param name="selectedPattern">ref struct の列挙子で compiler が選んだ解放 method</param>
    /// <param name="asynchronous">await foreach の真偽</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>解放による Run への非到達を選ばれた解放か解放の不在から証明できた場合に true</returns>
    private bool IsEnumeratorDisposalRunFree(
        ITypeSymbol enumerator,
        IMethodSymbol? selectedPattern,
        bool asynchronous,
        HashSet<ISymbol> visited
    )
    {
        if (enumerator is IDynamicTypeSymbol)
            return false;

        if (enumerator.IsRefLikeType)
        {
            var candidates = selectedPattern is null
                ? PatternDisposals(enumerator, asynchronous)
                : new[] { selectedPattern };
            return candidates.All(candidate => IsDisposeRunFree(candidate, asynchronous, visited));
        }

        if (FrameworkInterfaces.Disposal(enumerator, asynchronous) is { } disposal)
            return IsDisposeThroughInterfaceRunFree(
                enumerator,
                false,
                disposal,
                asynchronous,
                visited
            );

        return enumerator is INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct }
            && (enumerator.IsSealed || enumerator.IsValueType);
    }

    /// <summary>interface の解放 member の型による実装と非同期の解放の待機が Run へ到達しないことの判定</summary>
    /// <param name="receiver">解放される値の型</param>
    /// <param name="exact">値の実行時の型が <paramref name="receiver"/> に確定している真偽</param>
    /// <param name="disposal">compiler が呼ぶ interface の解放 member</param>
    /// <param name="asynchronous">非同期の解放の真偽</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>型が確定する解放の実装と待機する戻り値を証明できた場合に true</returns>
    private bool IsDisposeThroughInterfaceRunFree(
        ITypeSymbol receiver,
        bool exact,
        IMethodSymbol disposal,
        bool asynchronous,
        HashSet<ISymbol> visited
    ) =>
        IsInterfaceCallRunFree(receiver, exact, disposal, visited)
        && (!asynchronous || IsAwaitableRunFree(disposal.ReturnType, visited));

    /// <summary>選ばれた解放 method と非同期の解放の待機が Run へ到達しないことの判定</summary>
    /// <param name="dispose">解放 method</param>
    /// <param name="asynchronous">非同期の解放の真偽</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>method と待機する戻り値を証明できた場合に true</returns>
    private bool IsDisposeRunFree(
        IMethodSymbol dispose,
        bool asynchronous,
        HashSet<ISymbol> visited
    ) =>
        IsMethodRunFree(dispose, visited)
        && (!asynchronous || IsAwaitableRunFree(dispose.ReturnType, visited));

    /// <summary>ref struct の解放を pattern で呼び得る method</summary>
    /// <param name="type">ref struct の型</param>
    /// <param name="asynchronous">非同期の解放の真偽</param>
    /// <returns>引数なしで呼べる静的でない Dispose か DisposeAsync</returns>
    private static IEnumerable<IMethodSymbol> PatternDisposals(
        ITypeSymbol type,
        bool asynchronous
    ) =>
        type.GetMembers(asynchronous ? "DisposeAsync" : "Dispose")
            .OfType<IMethodSymbol>()
            .Where(method =>
                !method.IsStatic
                && method.Parameters.All(parameter => parameter.IsOptional || parameter.IsParams)
            );
}
