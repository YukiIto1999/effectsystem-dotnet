using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.AnalyzerScope;
using static EffectSystem.Analyzers.Facts.CapabilityMaterialFacts;
using static EffectSystem.Analyzers.Facts.EffectDelegateFacts;
using static EffectSystem.Analyzers.Facts.EffectOperationFacts;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;
using static EffectSystem.Analyzers.Facts.MethodBodyIndex;
using static EffectSystem.Analyzers.Facts.LocalValueFlow.LocalValueFlowFacts;
using static EffectSystem.Analyzers.Facts.RequirementType.RequirementTypeFacts;
using static EffectSystem.Analyzers.Facts.StorageMutability.StorageMutabilityFacts;

namespace EffectSystem.Analyzers.Facts;
/// <summary>副作用形 delegate の型判定</summary>
internal static class EffectDelegateFacts
{

    /// <summary>依存関係または副作用を実行できるdelegateを含む宣言型を判定する</summary>
    /// <param name="type">検査する宣言型</param>
    /// <returns>依存関係を提供する値を含む型の場合は <c>true</c></returns>
    internal static bool IsCapabilityMaterialType(ITypeSymbol type) =>
        IsDependencyInterface(type) || ContainsEffectShapedDelegate(type);

    /// <summary>入れ子型に隠れた副作用形 delegate の検出</summary>
    /// <param name="type">再帰的に検査する型</param>
    /// <returns>副作用形 delegate を含む型なら true</returns>
    internal static bool ContainsEffectShapedDelegate(ITypeSymbol type)
    {
        if (type.TypeKind == TypeKind.Delegate)
            return IsEffectShapedDelegate(type);

        if (type is IArrayTypeSymbol array)
            return ContainsEffectShapedDelegate(array.ElementType);

        return type is INamedTypeSymbol named &&
            named.TypeArguments.Any(ContainsEffectShapedDelegate);
    }

    /// <summary>非 generic task 返却を対象にする副作用形 delegate の識別</summary>
    /// <param name="type">検査する delegate 候補型</param>
    /// <returns>副作用形の呼出し口を持つ delegate なら true</returns>
    internal static bool IsEffectShapedDelegate(ITypeSymbol type)
        => IsEffectShapedDelegate(type, includeGenericTaskReturns: false);

    /// <summary>返却型規則を指定した副作用形 delegate の識別</summary>
    /// <param name="type">検査する delegate 候補型</param>
    /// <param name="includeGenericTaskReturns">値付き task 返却も対象に含めるかの真偽</param>
    /// <returns>副作用形の呼出し口を持つ delegate なら true</returns>
    internal static bool IsEffectShapedDelegate(
        ITypeSymbol type,
        bool includeGenericTaskReturns)
    {
        if (type is not INamedTypeSymbol
            {
                TypeKind: TypeKind.Delegate,
                DelegateInvokeMethod: { } invoke,
            })
        {
            return false;
        }

        if (invoke.ReturnsVoid)
            return true;

        var returnType = invoke.ReturnType.ToDisplayString();
        if (returnType == "System.Threading.Tasks.Task" ||
            returnType == "System.Threading.Tasks.ValueTask")
        {
            return true;
        }

        if (!includeGenericTaskReturns || invoke.ReturnType is not INamedTypeSymbol namedReturnType)
            return false;

        return namedReturnType.OriginalDefinition.ToDisplayString() is
            "System.Threading.Tasks.Task<TResult>" or
            "System.Threading.Tasks.ValueTask<TResult>";
    }

}
