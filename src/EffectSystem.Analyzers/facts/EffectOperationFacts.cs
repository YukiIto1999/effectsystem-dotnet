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
using static EffectSystem.Analyzers.Facts.LocalValueFlow.LocalValueFlowFacts;
using static EffectSystem.Analyzers.Facts.MethodBodyIndex;
using static EffectSystem.Analyzers.Facts.RequirementType.RequirementTypeFacts;
using static EffectSystem.Analyzers.Facts.StorageMutability.StorageMutabilityFacts;

namespace EffectSystem.Analyzers.Facts;

/// <summary>Effect 合成操作の構造判定</summary>
internal static class EffectOperationFacts
{
    /// <summary>要求能力を隠せる Effect 生成呼出しの識別</summary>
    /// <param name="invocation">検査する呼出し</param>
    /// <returns>要求能力迂回の起点になり得るなら true</returns>
    internal static bool CreatesRequirementBypassCandidate(IInvocationOperation invocation) =>
        IsNoRequirementsEffect(invocation.Type) || IsEffectAccessInvocation(invocation);

    /// <summary>要求能力値を callback に渡す Access 呼出しの識別</summary>
    /// <param name="invocation">検査する呼出し</param>
    /// <returns>EffectContext の Access 呼出しなら true</returns>
    internal static bool IsEffectAccessInvocation(IInvocationOperation invocation) =>
        !invocation.TargetMethod.IsStatic
        && invocation.TargetMethod.Name == "Access"
        && IsEffectContextType(invocation.TargetMethod.ContainingType);

    /// <summary>要求型を伝播する Effect 合成呼出しの識別</summary>
    /// <param name="invocation">検査する呼出し</param>
    /// <returns>Effect の合成関数呼出しなら true</returns>
    internal static bool IsEffectCompositionInvocation(IInvocationOperation invocation) =>
        (invocation.TargetMethod.Name == "Bind" || invocation.TargetMethod.Name == "SelectMany")
        && IsEffectType(invocation.Instance?.Type);

    /// <summary>Effect 合成の bind 引数位置の識別</summary>
    /// <param name="callback">引数位置を調べる callback operation</param>
    /// <param name="invocation">callback を受け取る呼出し</param>
    /// <returns>bind callback の引数位置なら true</returns>
    internal static bool IsEffectBindCallback(IOperation callback, IInvocationOperation invocation)
    {
        if (!IsEffectCompositionInvocation(invocation))
            return false;

        for (
            IOperation? operation = callback.Parent;
            operation is not null && !ReferenceEquals(operation, invocation);
            operation = operation.Parent
        )
        {
            if (operation is IArgumentOperation argument)
                return argument.Parameter?.Name == "bind";
        }

        return false;
    }

    /// <summary>delegate 包装の外側にある呼出しの抽出</summary>
    /// <param name="child">呼出しに包まれ得る子 operation</param>
    /// <returns>対応する呼出しまたは null</returns>
    internal static IInvocationOperation? AssociatedInvocation(IOperation child)
    {
        IOperation? operation = child.Parent;
        while (
            operation is IDelegateCreationOperation
            || operation is IConversionOperation
            || operation is IArgumentOperation
            || operation is IParenthesizedOperation
        )
        {
            operation = operation.Parent;
        }

        return operation as IInvocationOperation;
    }

    /// <summary>要求能力を隠す callback 内部の識別</summary>
    /// <param name="operation">親子関係を調べる操作</param>
    /// <returns>要求能力迂回候補の匿名関数内なら true</returns>
    internal static bool IsInsideRequirementBypassLambda(IOperation operation)
    {
        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            if (
                current is IAnonymousFunctionOperation function
                && AssociatedInvocation(function) is { } invocation
                && CreatesRequirementBypassCandidate(invocation)
            )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>operation 木の走査起点の抽出</summary>
    /// <param name="operation">木に属する operation</param>
    /// <returns>最上位の operation</returns>
    internal static IOperation RootOf(IOperation operation)
    {
        while (operation.Parent is not null)
            operation = operation.Parent;

        return operation;
    }
}
