using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>呼出しの構文を持たない using・foreach・await・event 登録・文字列変換が起動するコードの到達判定</summary>
internal sealed partial class RunReachability
{
    /// <summary>await が起動する GetAwaiter と awaiter の member が Run へ到達しないことの判定</summary>
    /// <param name="awaited">判定する await</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>framework の Task 系か起動先を全て証明できた場合に true</returns>
    private bool IsAwaitRunFree(IAwaitOperation awaited, HashSet<ISymbol> visited)
    {
        var type = awaited.Operation.Type;
        if (type is null or IDynamicTypeSymbol)
            return false;

        if (RunFreeFrameworkCatalog.IsRunFreeAwaitable(type))
            return true;

        var getAwaiter = FindCallable(type, "GetAwaiter", 0);
        if (getAwaiter is null || !IsMethodRunFree(getAwaiter, visited))
            return false;

        var awaiter = getAwaiter.ReturnType;
        return IsMemberRunFree(awaiter, "IsCompleted", 0, required: true, visited) &&
            IsMemberRunFree(awaiter, "GetResult", 0, required: true, visited) &&
            IsMemberRunFree(awaiter, "OnCompleted", 1, required: true, visited);
    }

    /// <summary>foreach が起動する列挙の member が Run へ到達しないことの判定</summary>
    /// <param name="loop">判定する foreach</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>配列と文字列か起動先を全て証明できた場合に true</returns>
    private bool IsEnumerationRunFree(IForEachLoopOperation loop, HashSet<ISymbol> visited)
    {
        var type = loop.Collection.Type;
        if (type is IArrayTypeSymbol || type?.SpecialType == SpecialType.System_String)
            return true;

        if (type is null or IDynamicTypeSymbol)
            return false;

        var getEnumerator = FindCallable(type, loop.IsAsynchronous ? "GetAsyncEnumerator" : "GetEnumerator", 0);
        if (getEnumerator is null || !IsMethodRunFree(getEnumerator, visited))
            return false;

        var enumerator = getEnumerator.ReturnType;
        return IsMemberRunFree(enumerator, loop.IsAsynchronous ? "MoveNextAsync" : "MoveNext", 0, required: true, visited) &&
            IsMemberRunFree(enumerator, "Current", 0, required: true, visited) &&
            IsMemberRunFree(enumerator, loop.IsAsynchronous ? "DisposeAsync" : "Dispose", 0, required: false, visited);
    }

    /// <summary>using が起動する解放が Run へ到達しないことの判定</summary>
    /// <param name="resources">解放する資源を宣言した operation か資源の式</param>
    /// <param name="asynchronous">await using の真偽</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>全ての資源の解放を証明できた場合に true</returns>
    private bool IsDisposalRunFree(IOperation resources, bool asynchronous, HashSet<ISymbol> visited) =>
        ResourceTypes(resources).All(type =>
            type is not null and not IDynamicTypeSymbol &&
            IsMemberRunFree(type, asynchronous ? "DisposeAsync" : "Dispose", 0, required: true, visited));

    /// <summary>event の登録と解除が起動する accessor が Run へ到達しないことの判定</summary>
    /// <param name="eventAssignment">判定する event の登録か解除</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>accessor を証明できた場合に true</returns>
    private bool IsEventRunFree(IEventAssignmentOperation eventAssignment, HashSet<ISymbol> visited)
    {
        if (eventAssignment.EventReference is not IEventReferenceOperation { Event: { } member })
            return false;

        var accessor = eventAssignment.Adds ? member.AddMethod : member.RemoveMethod;
        return accessor is not null && IsMethodRunFree(accessor, visited);
    }

    /// <summary>型の member の呼出しが Run へ到達しないことの判定</summary>
    /// <param name="type">member を持つ型</param>
    /// <param name="name">method か property の名前</param>
    /// <param name="parameterCount">method か property の getter の引数の個数</param>
    /// <param name="required">member が無ければ証明できない真偽</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>member を証明できた場合か必須でない member が無い場合に true</returns>
    private bool IsMemberRunFree(
        ITypeSymbol type,
        string name,
        int parameterCount,
        bool required,
        HashSet<ISymbol> visited)
    {
        var member = FindCallable(type, name, parameterCount);
        return member is null ? !required : IsMethodRunFree(member, visited);
    }

    /// <summary>補間文字列と文字列連結が暗黙に呼ぶ ToString が Run へ到達しない判定</summary>
    /// <param name="operation">判定する operation</param>
    /// <returns>文字列へ変換される全ての値が文字列・基本型・列挙型・framework の値型の場合と文字列への変換を含まない operation なら true</returns>
    private static bool IsTextRunFree(IOperation operation) =>
        operation switch
        {
            IInterpolatedStringOperation interpolated => interpolated.Parts
                .OfType<IInterpolationOperation>()
                .All(part => IsTextSafe(UnconvertedType(part.Expression))),
            IBinaryOperation { Type.SpecialType: SpecialType.System_String } concatenation =>
                IsTextSafe(UnconvertedType(concatenation.LeftOperand)) &&
                IsTextSafe(UnconvertedType(concatenation.RightOperand)),
            ICompoundAssignmentOperation { Type.SpecialType: SpecialType.System_String } compound =>
                IsTextSafe(UnconvertedType(compound.Value)),
            _ => true,
        };

    /// <summary>暗黙の変換を除いた operand の型</summary>
    /// <param name="operand">文字列へ変換される operand</param>
    /// <returns>boxing や暗黙の変換を外した元の式の型</returns>
    private static ITypeSymbol? UnconvertedType(IOperation operand) =>
        OperationTraversalFacts.UnwrapConversionsAndParentheses(operand).Type;

    /// <summary>文字列への変換が利用側の ToString を起動しない型の判定</summary>
    /// <param name="type">文字列へ変換される値の型</param>
    /// <returns>文字列・基本型・列挙型・framework の値型なら true</returns>
    private static bool IsTextSafe(ITypeSymbol? type) =>
        type is not null &&
        (type.SpecialType == SpecialType.System_String ||
         (type.IsValueType && type.SpecialType is not (SpecialType.None or SpecialType.System_Nullable_T)) ||
         type.TypeKind == TypeKind.Enum ||
         FrameworkCallFacts.IsValueType(type));

    /// <summary>using が解放する資源の型</summary>
    /// <param name="resources">資源を宣言した operation か資源の式</param>
    /// <returns>宣言した変数か式の型の列</returns>
    private static IEnumerable<ITypeSymbol?> ResourceTypes(IOperation resources) =>
        resources is IVariableDeclarationGroupOperation declarationGroup
            ? declarationGroup.Declarations.SelectMany(declaration => declaration.Declarators)
                .Select(declarator => (ITypeSymbol?)declarator.Symbol.Type)
            : new[] { resources.Type };

    /// <summary>型とその基底型から探す名前と引数の個数が一致する実装の呼出し先</summary>
    /// <param name="type">探す型</param>
    /// <param name="name">method か property の名前</param>
    /// <param name="parameterCount">method か property の getter の引数の個数</param>
    /// <returns>見つからなければ <c>null</c> となる最初に見つかった静的でない method か getter</returns>
    private static IMethodSymbol? FindCallable(ITypeSymbol type, string name, int parameterCount)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            var found = current.GetMembers(name)
                .Select(member => member switch
                {
                    IMethodSymbol method => method,
                    IPropertySymbol property => property.GetMethod,
                    _ => null,
                })
                .FirstOrDefault(callable => callable is { IsStatic: false } && callable.Parameters.Length == parameterCount);
            if (found is not null)
                return found;
        }

        return null;
    }
}
