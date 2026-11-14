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
            .All(receiver => IsResourceDisposalRunFree(receiver, asynchronous, visited));

    /// <summary>資源に対して compiler が選ぶ解放が Run へ到達しないことの判定</summary>
    /// <param name="resource">資源の静的な型と実行時の型と解放 pattern を束縛する位置</param>
    /// <param name="asynchronous">非同期の解放の真偽</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>compiler が選ぶ pattern か interface の解放の実装と待機を証明できた場合に true</returns>
    /// <remarks>
    /// 静的な型で選ばれる解放 method
    /// 実行時の型が確定した場合だけ決まる呼出し先
    /// </remarks>
    private bool IsResourceDisposalRunFree(
        ResourceReceiver resource,
        bool asynchronous,
        HashSet<ISymbol> visited
    )
    {
        if (
            resource is not { Declared: { } declared, Dispatch: { } dispatch }
            || declared is IDynamicTypeSymbol
            || !DisposalPattern.TrySelect(resource, declared, asynchronous, out var pattern)
        )
            return false;

        var disposal = pattern ?? FrameworkInterfaces.Disposal(dispatch, asynchronous);
        return disposal is not null
            && IsDisposeCallRunFree(dispatch, resource.Exact, disposal, asynchronous, visited);
    }

    /// <summary>foreach が列挙子に対して compiler が選ぶ解放が Run へ到達しないことの判定</summary>
    /// <param name="enumerator">GetEnumerator が返す列挙子の型</param>
    /// <param name="selectedDispose">compiler が選んだ解放 method で解放が不要なら <c>null</c></param>
    /// <param name="asynchronous">await foreach の真偽</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>解放による Run への非到達を選ばれた解放か解放の不在から証明できた場合に true</returns>
    private bool IsEnumeratorDisposalRunFree(
        ITypeSymbol enumerator,
        IMethodSymbol? selectedDispose,
        bool asynchronous,
        HashSet<ISymbol> visited
    )
    {
        if (enumerator is IDynamicTypeSymbol)
            return false;

        if (selectedDispose is { ContainingType.TypeKind: not TypeKind.Interface })
            return IsDisposeCallRunFree(enumerator, false, selectedDispose, asynchronous, visited);

        if (FrameworkInterfaces.Disposal(enumerator, asynchronous) is { } disposal)
            return IsDisposeCallRunFree(enumerator, false, disposal, asynchronous, visited);

        return enumerator is INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct }
            && (enumerator.IsSealed || enumerator.IsValueType);
    }

    /// <summary>選ばれた解放 method の呼出し先と非同期の解放の待機が Run へ到達しないことの判定</summary>
    /// <param name="receiver">解放される値の型</param>
    /// <param name="exact">値の実行時の型が <paramref name="receiver"/> に確定している真偽</param>
    /// <param name="dispose">compiler が選んだ pattern か interface の解放 method</param>
    /// <param name="asynchronous">非同期の解放の真偽</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>型が確定する解放の実装と待機する戻り値を証明できた場合に true</returns>
    private bool IsDisposeCallRunFree(
        ITypeSymbol receiver,
        bool exact,
        IMethodSymbol dispose,
        bool asynchronous,
        HashSet<ISymbol> visited
    ) =>
        IsMemberCallRunFree(receiver, exact, dispose, visited, out var target)
        && (!asynchronous || IsAwaitableRunFree(dispose.ReturnType, target, visited));
}
