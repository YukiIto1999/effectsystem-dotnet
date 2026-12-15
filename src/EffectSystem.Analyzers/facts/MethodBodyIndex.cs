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

/// <summary>同一 compilation 内のメソッド本体索引</summary>
internal static class MethodBodyIndex
{
    /// <summary>指定された操作が属する記録済みの制御フローの検索</summary>
    /// <param name="operation">所属先を調べる操作</param>
    /// <param name="methodBodies">検索対象のメソッド本体索引</param>
    /// <returns>指定された操作が属する制御フロー。記録されていない場合は <c>null</c></returns>
    internal static ControlFlowGraph? ContainingControlFlowGraph(
        IOperation operation,
        ConcurrentDictionary<IMethodSymbol, RecordedMethodBody> methodBodies
    )
    {
        foreach (var methodBody in methodBodies.Values)
        {
            foreach (var operationBlock in methodBody.OperationBlocks)
            {
                if (
                    operationBlock.Operation.Syntax.SyntaxTree == operation.Syntax.SyntaxTree
                    && operationBlock.Operation.Syntax.Span.Contains(operation.Syntax.Span)
                )
                {
                    return operationBlock.ControlFlowGraph;
                }
            }
        }

        return null;
    }

    /// <summary>method group 追跡に使う operation body の収集</summary>
    /// <param name="context">解析中の operation block 文脈</param>
    /// <param name="methodBodies">収集した本体の格納先</param>
    internal static void RecordMethodBody(
        OperationBlockAnalysisContext context,
        ConcurrentDictionary<IMethodSymbol, RecordedMethodBody> methodBodies
    )
    {
        if (context.OwningSymbol is not IMethodSymbol method)
            return;

        var recordOwningMethod = IsTraversableMethodBodyKind(method.MethodKind);
        var operationBlocks = recordOwningMethod
            ? ImmutableArray.CreateBuilder<RecordedMethodOperationBlock>(
                context.OperationBlocks.Length
            )
            : null;
        foreach (var operationBlock in context.OperationBlocks)
        {
            var controlFlowGraph = context.GetControlFlowGraph(operationBlock);
            operationBlocks?.Add(
                new RecordedMethodOperationBlock(operationBlock, controlFlowGraph)
            );
            new LocalFunctionBodyRecorder(
                controlFlowGraph,
                methodBodies,
                context.CancellationToken
            ).Visit(operationBlock);
        }

        if (operationBlocks is not null)
            methodBodies[MethodBodyKey(method)] = new RecordedMethodBody(
                method,
                operationBlocks.MoveToImmutable()
            );
    }

    /// <summary>partial 実装間で共有する本体索引 key の正規化</summary>
    /// <param name="method">索引へ格納する method</param>
    /// <returns>定義側へ正規化した method symbol</returns>
    internal static IMethodSymbol MethodBodyKey(IMethodSymbol method) =>
        (method.PartialDefinitionPart ?? method).OriginalDefinition;

    /// <summary>method group から本体を追跡できる種類の識別</summary>
    /// <param name="methodKind">検査する method 種別</param>
    /// <returns>method group の本体候補なら true</returns>
    internal static bool IsMethodGroupBodyKind(MethodKind methodKind) =>
        methodKind is MethodKind.Ordinary or MethodKind.LocalFunction;

    /// <summary>索引へ本体を記録する method 種別の識別</summary>
    /// <param name="methodKind">検査する method 種別</param>
    /// <returns>本体を追跡できる種別なら true</returns>
    internal static bool IsTraversableMethodBodyKind(MethodKind methodKind) =>
        IsMethodGroupBodyKind(methodKind) || methodKind == MethodKind.PropertyGet;

    /// <summary>参照先追跡に使うメソッド本体情報</summary>
    /// <param name="method">記録対象のメソッド</param>
    /// <param name="operationBlocks">本体を構成する操作ブロック</param>
    internal sealed class RecordedMethodBody(
        IMethodSymbol method,
        ImmutableArray<RecordedMethodOperationBlock> operationBlocks
    )
    {
        /// <summary>索引 entry が表す method symbol</summary>
        internal IMethodSymbol Method { get; } = method;

        /// <summary>method 本体を構成する operation block 群</summary>
        internal ImmutableArray<RecordedMethodOperationBlock> OperationBlocks { get; } =
            operationBlocks;
    }

    /// <summary>メソッド本体を表す操作と制御フローの組</summary>
    /// <param name="operation">本体を表す操作</param>
    /// <param name="controlFlowGraph">本体の制御フロー</param>
    internal sealed class RecordedMethodOperationBlock(
        IOperation operation,
        ControlFlowGraph controlFlowGraph
    )
    {
        /// <summary>制御フローを構築した本体 operation</summary>
        internal IOperation Operation { get; } = operation;

        /// <summary>本体 operation に対応する制御フロー</summary>
        internal ControlFlowGraph ControlFlowGraph { get; } = controlFlowGraph;
    }

    /// <summary>ローカル関数と匿名関数の本体情報を収集する走査器</summary>
    /// <param name="containingControlFlowGraph">関数を含む制御フロー</param>
    /// <param name="methodBodies">収集したメソッド本体の格納先</param>
    /// <param name="cancellationToken">走査の中断通知</param>
    internal sealed class LocalFunctionBodyRecorder(
        ControlFlowGraph containingControlFlowGraph,
        ConcurrentDictionary<IMethodSymbol, RecordedMethodBody> methodBodies,
        CancellationToken cancellationToken
    ) : OperationWalker
    {
        /// <summary>入れ子の匿名関数本体へ走査を拡張する処理</summary>
        /// <param name="operation">走査中の匿名関数</param>
        public override void VisitAnonymousFunction(IAnonymousFunctionOperation operation)
        {
            var flowOperation = FindFlowAnonymousFunction(
                containingControlFlowGraph,
                operation.Symbol
            );
            if (flowOperation is null)
                return;

            var controlFlowGraph = containingControlFlowGraph.GetAnonymousFunctionControlFlowGraph(
                flowOperation,
                cancellationToken
            );
            new LocalFunctionBodyRecorder(controlFlowGraph, methodBodies, cancellationToken).Visit(
                operation.Body
            );
        }

        /// <summary>ローカル関数本体を索引へ登録する走査</summary>
        /// <param name="operation">走査中のローカル関数</param>
        public override void VisitLocalFunction(ILocalFunctionOperation operation)
        {
            if (operation.Body is not { } body)
                return;

            var controlFlowGraph = containingControlFlowGraph.GetLocalFunctionControlFlowGraph(
                operation.Symbol,
                cancellationToken
            );
            methodBodies[MethodBodyKey(operation.Symbol)] = new RecordedMethodBody(
                operation.Symbol,
                [new RecordedMethodOperationBlock(body, controlFlowGraph)]
            );
            new LocalFunctionBodyRecorder(controlFlowGraph, methodBodies, cancellationToken).Visit(
                body
            );
        }

        /// <summary>制御フローブロック内にある対象匿名関数の検索</summary>
        /// <param name="controlFlowGraph">検索対象の制御フロー</param>
        /// <param name="symbol">照合する匿名関数シンボル</param>
        /// <returns>対象匿名関数の flow operation または null</returns>
        private static IFlowAnonymousFunctionOperation? FindFlowAnonymousFunction(
            ControlFlowGraph controlFlowGraph,
            IMethodSymbol symbol
        )
        {
            foreach (var block in controlFlowGraph.Blocks)
            {
                foreach (var operation in block.Operations)
                {
                    if (FindFlowAnonymousFunction(operation, symbol) is { } match)
                        return match;
                }

                if (
                    block.BranchValue is { } branchValue
                    && FindFlowAnonymousFunction(branchValue, symbol) is { } branchMatch
                )
                {
                    return branchMatch;
                }
            }

            return null;
        }

        /// <summary>operation 部分木内にある対象匿名関数の検索</summary>
        /// <param name="operation">検索対象の operation</param>
        /// <param name="symbol">照合する匿名関数シンボル</param>
        /// <returns>対象匿名関数の flow operation または null</returns>
        private static IFlowAnonymousFunctionOperation? FindFlowAnonymousFunction(
            IOperation operation,
            IMethodSymbol symbol
        )
        {
            if (
                operation is IFlowAnonymousFunctionOperation anonymousFunction
                && SymbolEqualityComparer.Default.Equals(anonymousFunction.Symbol, symbol)
            )
            {
                return anonymousFunction;
            }

            foreach (var child in operation.ChildOperations)
            {
                if (FindFlowAnonymousFunction(child, symbol) is { } match)
                    return match;
            }

            return null;
        }
    }
}
