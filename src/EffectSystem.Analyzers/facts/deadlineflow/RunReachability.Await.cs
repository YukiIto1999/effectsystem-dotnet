using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>await が起動する GetAwaiter・IsCompleted・GetResult と未完了のとき登録される継続の到達判定</summary>
internal sealed partial class RunReachability
{
    /// <summary>await が compiler の選択で起動する awaiter の member と継続の登録が Run へ到達しないことの判定</summary>
    /// <param name="awaited">判定する await</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>compiler が選んだ await の全ての呼出し先を証明できた場合に true</returns>
    private bool IsAwaitRunFree(IAwaitOperation awaited, HashSet<ISymbol> visited)
    {
        var type = awaited.Operation.Type;
        if (type is null or IDynamicTypeSymbol)
            return false;

        if (RunFreeFrameworkCatalog.IsRunFreeAwaitable(type))
            return true;

        if (RunFreeFrameworkCatalog.IsSourceBackedAwaitable(type))
            return _origins.IsOperandProven(awaited.Operation);

        if (
            awaited.Syntax is not AwaitExpressionSyntax syntax
            || awaited.SemanticModel is not { } semanticModel
        )
            return false;

        var selected = semanticModel.GetAwaitExpressionInfo(syntax);
        return !selected.IsDynamic
            && IsAwaiterRunFree(
                selected.GetAwaiterMethod,
                selected.IsCompletedProperty?.GetMethod,
                selected.GetResultMethod,
                visited
            );
    }

    /// <summary>構文を持たない暗黙の await の対象の型が Run へ到達しないことの判定</summary>
    /// <param name="type">暗黙に待機する値の型</param>
    /// <param name="producer">待機する値を返す実行時に確定した method で確定できなければ <c>null</c></param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>型が持つ awaiter の全ての呼出し先を証明できた場合に true</returns>
    /// <remarks>framework の ValueTask 系の型を型だけでなく <paramref name="producer"/> の戻り値の起源から証明する扱い</remarks>
    private bool IsAwaitableRunFree(
        ITypeSymbol? type,
        IMethodSymbol? producer,
        HashSet<ISymbol> visited
    )
    {
        if (type is null or IDynamicTypeSymbol)
            return false;

        if (RunFreeFrameworkCatalog.IsRunFreeAwaitable(type))
            return true;

        if (RunFreeFrameworkCatalog.IsSourceBackedAwaitable(type))
            return producer is not null && _origins.IsProducerProven(producer);

        var getAwaiter = FindCallable(type, "GetAwaiter", 0);
        var awaiter = getAwaiter?.ReturnType;
        return awaiter is not null
            && IsAwaiterRunFree(
                getAwaiter,
                FindCallable(awaiter, "IsCompleted", 0),
                FindCallable(awaiter, "GetResult", 0),
                visited
            );
    }

    /// <summary>awaiter の取得と完了の確認と結果の取得と継続の登録が Run へ到達しないことの判定</summary>
    /// <param name="getAwaiter">選ばれた GetAwaiter</param>
    /// <param name="isCompleted">選ばれた IsCompleted の getter</param>
    /// <param name="getResult">選ばれた GetResult</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>全ての member の呼出し先を解決して証明できた場合に true</returns>
    private bool IsAwaiterRunFree(
        IMethodSymbol? getAwaiter,
        IMethodSymbol? isCompleted,
        IMethodSymbol? getResult,
        HashSet<ISymbol> visited
    ) =>
        getAwaiter is not null
        && isCompleted is not null
        && getResult is not null
        && IsMethodRunFree(getAwaiter.ReducedFrom ?? getAwaiter, visited)
        && IsMethodRunFree(isCompleted, visited)
        && IsMethodRunFree(getResult, visited)
        && IsContinuationRunFree(getAwaiter.ReturnType, visited);

    /// <summary>未完了の awaiter に compiler が登録する継続の呼出し先が Run へ到達しないことの判定</summary>
    /// <param name="awaiter">GetAwaiter が返す awaiter の型</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>compiler が選ぶ継続登録の実装を確定して証明できた場合に true</returns>
    private bool IsContinuationRunFree(ITypeSymbol awaiter, HashSet<ISymbol> visited) =>
        FrameworkInterfaces.Continuation(awaiter) is { } continuation
        && IsInterfaceCallRunFree(awaiter, false, continuation, visited);
}
