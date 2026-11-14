using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts;

/// <summary>foreach が列挙を出るとき compiler が実行する列挙子の解放の有無</summary>
internal static class EnumeratorDisposalFacts
{
    /// <summary>foreach が列挙を出る経路で列挙子の解放が実行され得るかの判定</summary>
    /// <param name="loop">判定する foreach</param>
    /// <returns>解放の不在を証明できなければ true</returns>
    /// <remarks>
    /// 証明できる不在の対象は同期の索引走査へ変換する配列・文字列・core library の span
    /// 証明できる不在の対象は解放の interface を実装しない sealed な class と struct の列挙子
    /// </remarks>
    internal static bool MayDispose(IForEachLoopOperation loop)
    {
        var expression = loop.Collection;
        while (
            expression is IConversionOperation { IsImplicit: true, OperatorMethod: null } conversion
        )
            expression = conversion.Operand;
        if (expression.Type is not { } collection || collection is IDynamicTypeSymbol)
            return true;
        if (
            !loop.IsAsynchronous && IsIndexedCollection(collection, loop.SemanticModel?.Compilation)
        )
            return false;
        if (
            loop.Syntax is not CommonForEachStatementSyntax syntax
            || loop.SemanticModel is not { } semanticModel
        )
            return true;

        var selected = semanticModel.GetForEachStatementInfo(syntax);
        if (
            selected.DisposeMethod is not null
            || selected.GetEnumeratorMethod is not { } getEnumerator
        )
            return true;

        return !IsDisposalAbsent(
            getEnumerator.ReturnType,
            loop.IsAsynchronous,
            semanticModel.Compilation
        );
    }

    /// <summary>compiler が列挙子を作らず索引で走査する同期列挙の型の判定</summary>
    /// <param name="collection">列挙の暗黙変換より前の型</param>
    /// <param name="compilation">framework の型を解決する compilation</param>
    /// <returns>配列か文字列か core library の span なら true</returns>
    private static bool IsIndexedCollection(ITypeSymbol collection, Compilation? compilation)
    {
        if (collection is IArrayTypeSymbol || collection.SpecialType == SpecialType.System_String)
            return true;
        if (
            collection is not INamedTypeSymbol { IsRefLikeType: true } named
            || compilation is null
            || !SymbolEqualityComparer.Default.Equals(
                named.ContainingAssembly,
                compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly
            )
        )
            return false;
        return SymbolEqualityComparer.Default.Equals(
                named.OriginalDefinition,
                compilation.GetTypeByMetadataName("System.Span`1")
            )
            || SymbolEqualityComparer.Default.Equals(
                named.OriginalDefinition,
                compilation.GetTypeByMetadataName("System.ReadOnlySpan`1")
            );
    }

    /// <summary>compiler が解放を実行しない列挙子の型の判定</summary>
    /// <param name="enumerator">GetEnumerator が返す列挙子の型</param>
    /// <param name="asynchronous">await foreach の真偽</param>
    /// <param name="compilation">解放の interface を解決する compilation</param>
    /// <returns>実行時の型が確定する解放の interface を実装しない class か struct なら true</returns>
    private static bool IsDisposalAbsent(
        ITypeSymbol enumerator,
        bool asynchronous,
        Compilation compilation
    )
    {
        if (
            enumerator is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct }
            || !(enumerator.IsSealed || enumerator.IsValueType)
        )
            return false;

        var disposable = asynchronous
            ? compilation.GetTypeByMetadataName("System.IAsyncDisposable")
            : compilation.GetSpecialType(SpecialType.System_IDisposable);
        if (disposable is null)
            return false;
        var interfaces = enumerator.AllInterfaces;
        for (var index = 0; index < interfaces.Length; index++)
        {
            if (SymbolEqualityComparer.Default.Equals(interfaces[index], disposable))
                return false;
        }
        return true;
    }
}
