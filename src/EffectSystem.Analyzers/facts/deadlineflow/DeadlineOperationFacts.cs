using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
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

    /// <summary>operation が受け取った Deadline の範囲にある真偽の判定</summary>
    /// <param name="operation">所属範囲を調べる operation</param>
    /// <param name="unit">operation を含む最上位の単位</param>
    /// <param name="symbols">Deadline の symbol 照合器</param>
    /// <returns>外側の method か関数が Deadline 型の引数を持つなら true</returns>
    internal static bool HasIncomingDeadline(
        IOperation operation,
        DeadlineUnit unit,
        DeadlineSymbols symbols
    )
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
            if (
                !parameters.IsDefaultOrEmpty
                && parameters.Any(parameter => symbols.IsDeadline(parameter.Type))
            )
                return true;
        }

        return false;
    }

    /// <summary>実引数に対応する呼出し先の引数</summary>
    /// <param name="argument">呼出しの実引数</param>
    /// <param name="method">呼出し先の method か delegate の呼出しで呼び出される method</param>
    /// <returns>対応が無ければ <c>null</c> となる実引数の位置に対応する引数</returns>
    internal static IParameterSymbol? ParameterOf(CallArgument argument, IMethodSymbol method)
    {
        var ordinal = argument.Parameter?.Ordinal ?? -1;
        ImmutableArray<IParameterSymbol> parameters = method.Parameters;
        return ordinal >= 0 && ordinal < parameters.Length ? parameters[ordinal] : null;
    }

    /// <summary>delegate 型の値を保持する field か property の判定</summary>
    /// <param name="member">判定する symbol</param>
    /// <returns>delegate 型の field か property なら true</returns>
    internal static bool IsDelegateMember(ISymbol member) =>
        member switch
        {
            IFieldSymbol field => field.Type.TypeKind == TypeKind.Delegate,
            IPropertySymbol property => property.Type.TypeKind == TypeKind.Delegate,
            _ => false,
        };

    /// <summary>型の宣言に書かれた primary constructor の引数の判定</summary>
    /// <param name="parameter">判定する引数</param>
    /// <returns>型の状態として本体から参照される primary constructor の引数なら true</returns>
    internal static bool IsPrimaryParameter(IParameterSymbol parameter) =>
        parameter.DeclaringSyntaxReferences.Any(reference =>
            reference.GetSyntax()
                is ParameterSyntax { Parent: ParameterListSyntax { Parent: TypeDeclarationSyntax } }
        );

    /// <summary>record の primary constructor の引数が初期化する positional property</summary>
    /// <param name="parameter">primary constructor の引数</param>
    /// <returns>record の引数でなければ <c>null</c> となる同名の delegate 型の property</returns>
    internal static IPropertySymbol? PositionalPropertyOf(IParameterSymbol parameter) =>
        parameter.ContainingSymbol.ContainingType is { IsRecord: true } recordType
            ? recordType
                .GetMembers(parameter.Name)
                .OfType<IPropertySymbol>()
                .FirstOrDefault(property => property.Type.TypeKind == TypeKind.Delegate)
            : null;

    /// <summary>呼出し先が実行時の型で決まる dispatch の判定</summary>
    /// <param name="method">呼び出す method</param>
    /// <returns>virtual・abstract・override・interface の member なら true</returns>
    internal static bool IsDispatched(IMethodSymbol method) =>
        method.IsVirtual
        || method.IsAbstract
        || method.IsOverride
        || method.ContainingType.TypeKind == TypeKind.Interface;

    /// <summary>効果を実行する <c>EffectRuntime.Run</c> か内部の <c>Effect.Run</c> の判定</summary>
    /// <param name="method">判定する method</param>
    /// <returns>効果の実行 method なら true</returns>
    internal static bool IsEffectRun(IMethodSymbol method) =>
        method.Name == "Run"
        && (
            method
                .ContainingType.OriginalDefinition.ToDisplayString()
                .StartsWith(EffectRuntimeMetadataPrefix, StringComparison.Ordinal)
            || EffectTypeFacts.IsDirectEffectRun(method)
        );
}
