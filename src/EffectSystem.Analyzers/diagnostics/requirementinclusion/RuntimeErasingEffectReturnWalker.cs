using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.EffectDelegateFacts;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;
using static EffectSystem.Analyzers.Facts.LocalValueFlow.LocalValueFlowFacts;
using static EffectSystem.Analyzers.Facts.MethodBodyIndex;
using static EffectSystem.Analyzers.Facts.OperationTraversalFacts;
using static EffectSystem.Analyzers.Facts.RequirementType.RequirementTypeFacts;

namespace EffectSystem.Analyzers.Diagnostics.RequirementInclusion;

/// <summary>実行時型を消去した Effect 返却値の走査器</summary>
/// <param name="controlFlowGraph">検査対象の制御フロー</param>
/// <param name="outerRequirements">外側の効果が宣言する要求能力</param>
/// <param name="report">型消去を報告する処理</param>
/// <param name="visitMethodBody">参照先メソッド本体を追跡する処理</param>
internal sealed class RuntimeErasingEffectReturnWalker(
    ControlFlowGraph controlFlowGraph,
    ITypeSymbol outerRequirements,
    Action<IOperation, ITypeSymbol> report,
    Action<IMethodSymbol>? visitMethodBody = null
) : OperationWalker
{
    /// <summary>同じ conversion 位置に対する重複診断の抑止集合</summary>
    private readonly HashSet<int> _reportedPositions = [];

    /// <summary>返却された Effect 値の要求型消去解析</summary>
    /// <param name="operation">return operation</param>
    public override void VisitReturn(IReturnOperation operation)
    {
        if (operation.ReturnedValue is null)
            return;

        AnalyzeReturnedValue(
            operation.ReturnedValue,
            new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default)
        );
        base.VisitReturn(operation);
    }

    /// <summary>入れ子の匿名関数本体に対する走査の打切り</summary>
    /// <param name="operation">anonymous function operation</param>
    public override void VisitAnonymousFunction(IAnonymousFunctionOperation operation)
    {
        // lambda/local function 本体へ降下しない
    }

    /// <summary>入れ子の local function 本体に対する走査の打切り</summary>
    /// <param name="operation">local function operation</param>
    public override void VisitLocalFunction(ILocalFunctionOperation operation)
    {
        // lambda/local function 本体へ降下しない
    }

    /// <summary>返却値から参照されるメソッド本体の追跡登録</summary>
    /// <param name="operation">invocation operation</param>
    public override void VisitInvocation(IInvocationOperation operation)
    {
        base.VisitInvocation(operation);
        if (IsMethodGroupBodyKind(operation.TargetMethod.MethodKind))
            visitMethodBody?.Invoke(operation.TargetMethod);
    }

    /// <summary>返却値から参照される getter 本体の追跡登録</summary>
    /// <param name="operation">property reference operation</param>
    public override void VisitPropertyReference(IPropertyReferenceOperation operation)
    {
        base.VisitPropertyReference(operation);
        if (operation.Property.GetMethod is { } getter)
            visitMethodBody?.Invoke(getter);
    }

    /// <summary>返却値の由来をたどる再帰解析</summary>
    /// <param name="operation">解析する返却値 operation</param>
    /// <param name="visited">循環を防ぐ訪問済み local 集合</param>
    private void AnalyzeReturnedValue(IOperation operation, HashSet<ILocalSymbol> visited)
    {
        operation = UnwrapParentheses(operation);

        if (operation is ILocalReferenceOperation local)
        {
            var nextVisited = CopyVisitedSymbols(visited);
            if (!nextVisited.Add(local.Local))
                return;

            foreach (
                var value in ReachingLocalValues(
                    local.Local,
                    controlFlowGraph,
                    local.Syntax.SpanStart
                )
            )
            {
                AnalyzeReturnedValue(value, CopyVisitedSymbols(nextVisited));
            }
            return;
        }

        if (operation is IConditionalOperation conditional)
        {
            AnalyzeReturnedValue(conditional.WhenTrue, CopyVisitedSymbols(visited));
            if (conditional.WhenFalse is { } whenFalse)
            {
                AnalyzeReturnedValue(whenFalse, CopyVisitedSymbols(visited));
            }
            return;
        }

        if (operation is not IConversionOperation conversion)
            return;

        if (
            TryGetEffectRequirements(conversion.Type, out var convertedRequirements)
            && SymbolEqualityComparer.Default.Equals(convertedRequirements, outerRequirements)
            && TryGetRuntimeErasedUnincludedRequirements(
                conversion.Operand,
                CopyVisitedSymbols(visited),
                crossedRuntimeType: false,
                out var innerRequirements
            )
        )
        {
            if (_reportedPositions.Add(conversion.Syntax.SpanStart))
                report(conversion, innerRequirements);
            return;
        }

        AnalyzeReturnedValue(conversion.Operand, visited);
    }

    /// <summary>実行時型への変換を経由して追加された依存関係型の検索</summary>
    /// <param name="operation">由来を調べる operation</param>
    /// <param name="visited">循環を防ぐ訪問済み local 集合</param>
    /// <param name="crossedRuntimeType">runtime 型を通過済みなら true</param>
    /// <param name="requirements">外側の処理が提供しない依存関係型の格納先</param>
    /// <returns>外側の処理が提供しない依存関係型が見つかった場合は <c>true</c></returns>
    private bool TryGetRuntimeErasedUnincludedRequirements(
        IOperation operation,
        HashSet<ILocalSymbol> visited,
        bool crossedRuntimeType,
        out ITypeSymbol requirements
    )
    {
        operation = UnwrapParentheses(operation);

        if (operation is IConversionOperation conversion)
        {
            var crossesRuntimeType =
                crossedRuntimeType
                || IsObjectOrDynamic(conversion.Type)
                || conversion.Syntax
                    is CastExpressionSyntax
                    {
                        Type: IdentifierNameSyntax { Identifier.ValueText: "dynamic" },
                    };
            return TryGetRuntimeErasedUnincludedRequirements(
                conversion.Operand,
                visited,
                crossesRuntimeType,
                out requirements
            );
        }

        if (operation is ILocalReferenceOperation local && IsObjectOrDynamic(local.Local.Type))
        {
            var nextVisited = CopyVisitedSymbols(visited);
            if (!nextVisited.Add(local.Local))
            {
                requirements = null!;
                return false;
            }

            foreach (
                var value in ReachingLocalValues(
                    local.Local,
                    controlFlowGraph,
                    local.Syntax.SpanStart
                )
            )
            {
                if (
                    TryGetRuntimeErasedUnincludedRequirements(
                        value,
                        CopyVisitedSymbols(nextVisited),
                        crossedRuntimeType: true,
                        out requirements
                    )
                )
                {
                    return true;
                }
            }
        }

        if (
            crossedRuntimeType
            && TryGetEffectRequirements(operation.Type, out requirements)
            && HasUnincludedRequirements(requirements, outerRequirements)
        )
        {
            return true;
        }

        requirements = null!;
        return false;
    }

    /// <summary>型消去に使われる runtime 型かの判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns>object または dynamic なら true</returns>
    private static bool IsObjectOrDynamic(ITypeSymbol? type) =>
        type?.SpecialType == SpecialType.System_Object || type?.TypeKind == TypeKind.Dynamic;
}
