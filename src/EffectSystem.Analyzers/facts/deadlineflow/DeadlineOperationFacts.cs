using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>Deadline 由来の遅延の追跡に使う operation 木の構造判定</summary>
internal static class DeadlineOperationFacts
{
    /// <summary>EffectRuntime の metadata 名の接頭辞</summary>
    private const string EffectRuntimeMetadataPrefix = "EffectSystem.Domain.EffectRuntime";

    /// <summary>operation 木の最上位の operation</summary>
    /// <param name="operation">木に属する operation</param>
    /// <returns>本体の起点になる operation</returns>
    internal static IOperation Topmost(IOperation operation)
    {
        var current = operation;
        while (current.Parent is { } parent)
            current = parent;

        return current;
    }

    /// <summary>operation を直接含む入れ子の関数</summary>
    /// <param name="operation">所属先を調べる operation</param>
    /// <returns>該当しなければ <c>null</c> となる最も内側の匿名関数か local function</returns>
    internal static IOperation? EnclosingFunction(IOperation operation)
    {
        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            if (current is IAnonymousFunctionOperation or ILocalFunctionOperation)
                return current;
        }

        return null;
    }

    /// <summary>operation が受け取った Deadline の範囲にあるかの判定</summary>
    /// <param name="operation">所属範囲を調べる operation</param>
    /// <param name="unit">operation を含む最上位の単位</param>
    /// <param name="symbols">Deadline の symbol 照合器</param>
    /// <returns>外側の method か関数が Deadline 型の引数を持つなら true</returns>
    internal static bool HasIncomingDeadline(IOperation operation, DeadlineUnit unit, DeadlineSymbols symbols)
    {
        if (unit.Parameters.Any(parameter => symbols.IsDeadline(parameter.Type)))
            return true;

        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            var parameters = current switch
            {
                IAnonymousFunctionOperation function => function.Symbol.Parameters,
                ILocalFunctionOperation local => local.Symbol.Parameters,
                _ => default,
            };
            if (!parameters.IsDefaultOrEmpty && parameters.Any(parameter => symbols.IsDeadline(parameter.Type)))
                return true;
        }

        return false;
    }

    /// <summary>単位が自分で Deadline を作るかの判定</summary>
    /// <param name="unit">判定する単位</param>
    /// <param name="symbols">Deadline の symbol 照合器</param>
    /// <returns><c>Deadline.FromBudget</c> の呼出しか <c>Deadline</c> の構築を含むなら true</returns>
    internal static bool CreatesDeadline(DeadlineUnit unit, DeadlineSymbols symbols) =>
        unit.Operations().Any(operation => operation switch
        {
            IInvocationOperation invocation => symbols.IsFromBudget(invocation.TargetMethod),
            IObjectCreationOperation creation => symbols.IsDeadline(creation.Type),
            _ => false,
        });

    /// <summary>効果を実行する <c>EffectRuntime.Run</c> か内部の <c>Effect.Run</c> かの判定</summary>
    /// <param name="method">判定する method</param>
    /// <returns>効果の実行 method なら true</returns>
    internal static bool IsEffectRun(IMethodSymbol method) =>
        method.Name == "Run" &&
        (method.ContainingType.OriginalDefinition.ToDisplayString()
             .StartsWith(EffectRuntimeMetadataPrefix, StringComparison.Ordinal) ||
         EffectTypeFacts.IsDirectEffectRun(method));
}
