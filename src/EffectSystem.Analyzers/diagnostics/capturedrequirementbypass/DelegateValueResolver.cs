using System;
using System.Collections.Generic;
using EffectSystem.Analyzers.Facts;
using EffectSystem.Analyzers.Facts.LocalValueFlow;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.LocalValueFlow.LocalValueFlowFacts;
using static EffectSystem.Analyzers.Facts.OperationTraversalFacts;

namespace EffectSystem.Analyzers.Diagnostics.CapturedRequirementBypass;

/// <summary>delegate 値の発生源を再帰的に解決する解析器</summary>
/// <param name="root">ローカル定義を探索する操作ルート</param>
/// <param name="controlFlowGraph">到達値を解決する制御フロー</param>
/// <param name="report">捕捉依存を報告する処理</param>
/// <param name="bodyClosure">参照先本体の閉包解析</param>
/// <param name="visitDelegateMember">delegate メンバを追跡する処理</param>
/// <param name="visitDelegateBody">delegate 返却本体を追跡する処理</param>
internal sealed class DelegateValueResolver(
    IOperation root,
    ControlFlowGraph? controlFlowGraph,
    Action<IOperation, ISymbol> report,
    RequirementBypassBodyClosure bodyClosure,
    Action<ISymbol> visitDelegateMember,
    Action<IMethodSymbol> visitDelegateBody
)
{
    /// <summary>delegate 値の形に応じた発生源解析</summary>
    /// <param name="value">発生源を解決する delegate 値</param>
    /// <param name="visited">循環を防ぐ訪問済み symbol 集合</param>
    internal void Analyze(IOperation value, HashSet<ISymbol> visited)
    {
        value = UnwrapConversionsAndParentheses(value);
        if (value is IDelegateCreationOperation delegateCreation)
            value = delegateCreation.Target;

        if (
            AnalyzeBranches(value, visited)
            || AnalyzeStorageReference(value, visited)
            || AnalyzeDirectValue(value)
        )
        {
            return;
        }

        AnalyzeMethodReference(value);
    }

    /// <summary>分岐で選ばれる全 delegate 値の展開</summary>
    /// <param name="value">分岐候補となる operation</param>
    /// <param name="visited">訪問済み symbol 集合</param>
    /// <returns>分岐 operation を処理したなら true</returns>
    private bool AnalyzeBranches(IOperation value, HashSet<ISymbol> visited)
    {
        if (value is IConditionalOperation conditional)
        {
            Analyze(conditional.WhenTrue, CopyVisitedSymbols(visited));
            if (conditional.WhenFalse is { } whenFalse)
                Analyze(whenFalse, CopyVisitedSymbols(visited));
            return true;
        }

        if (value is ICoalesceOperation coalesce)
        {
            Analyze(coalesce.Value, CopyVisitedSymbols(visited));
            if (!IsKnownPresent(coalesce.Value))
                Analyze(coalesce.WhenNull, CopyVisitedSymbols(visited));
            return true;
        }

        if (value is ICoalesceAssignmentOperation coalesced)
        {
            Analyze(coalesced.Target, CopyVisitedSymbols(visited));
            if (
                DelegateMemberDefinitionIndex.DelegateMemberOf(coalesced.Target) is null
                && !IsKnownPresent(coalesced.Target)
            )
                Analyze(coalesced.Value, CopyVisitedSymbols(visited));
            return true;
        }

        if (value is ISwitchExpressionOperation switchExpression)
        {
            foreach (var arm in switchExpression.Arms)
                Analyze(arm.Value, CopyVisitedSymbols(visited));
            return true;
        }

        return false;
    }

    /// <summary>storage に保持された delegate 値の追跡</summary>
    /// <param name="value">storage 参照候補の operation</param>
    /// <param name="visited">訪問済み symbol 集合</param>
    /// <returns>storage 参照を処理したなら true</returns>
    private bool AnalyzeStorageReference(IOperation value, HashSet<ISymbol> visited)
    {
        if (
            value is ILocalReferenceOperation
            {
                Local.Type.TypeKind: TypeKind.Delegate,
            } localReference
        )
        {
            if (!visited.Add(localReference.Local))
                return true;

            var definitions = controlFlowGraph is null
                ? LastLocalDefinition(localReference.Local, localReference.Syntax.SpanStart)
                : ReachingLocalValues(
                    localReference.Local,
                    controlFlowGraph,
                    localReference.Syntax.SpanStart
                );
            foreach (var definition in definitions)
                Analyze(definition, CopyVisitedSymbols(visited));
            return true;
        }

        if (
            value is IFieldReferenceOperation
            {
                Field.Type.TypeKind: TypeKind.Delegate,
            } fieldReference
        )
        {
            if (!visited.Add(fieldReference.Field))
                return true;
            visitDelegateMember(fieldReference.Field);
            return true;
        }

        if (
            value is IPropertyReferenceOperation
            {
                Property.Type.TypeKind: TypeKind.Delegate,
            } propertyReference
        )
        {
            if (!visited.Add(propertyReference.Property))
                return true;
            visitDelegateMember(propertyReference.Property);

            if (propertyReference.Property.GetMethod is { } getter)
                bodyClosure.VisitMethodBody(getter);
            return true;
        }

        return false;
    }

    /// <summary>直接指定された delegate 発生源の解析</summary>
    /// <param name="value">直接解析する operation</param>
    /// <returns>直接解析対象を処理したなら true</returns>
    private bool AnalyzeDirectValue(IOperation value)
    {
        if (value is IAnonymousFunctionOperation function)
        {
            new CapturedInterfaceWalker(
                function,
                report,
                bodyClosure.Classifier,
                visitMethodBody: bodyClosure.VisitMethodBody
            ).Visit(function.Body);
            return true;
        }

        if (value is IInvocationOperation { Type.TypeKind: TypeKind.Delegate } invocation)
        {
            visitDelegateBody(invocation.TargetMethod);
            return true;
        }

        return false;
    }

    /// <summary>method group が参照する本体の追跡</summary>
    /// <param name="value">method reference 候補の operation</param>
    private void AnalyzeMethodReference(IOperation value)
    {
        if (value is not IMethodReferenceOperation methodReference)
            return;

        if (methodReference.Method.MethodKind == MethodKind.LocalFunction)
        {
            bodyClosure.AnalyzeLocalFunctionReference(methodReference, root, report);
            return;
        }

        bodyClosure.AnalyzeOrdinaryMethodReference(methodReference, report);
    }

    /// <summary>左辺か合体代入の代入先が右辺を評価しないと証明できる local の判定</summary>
    /// <param name="existing">null でなければ残る左辺か合体代入の代入先</param>
    /// <returns>全ての書込みを位置で追えて、到達する全ての定義値が null でないと式の形から証明できる local なら true</returns>
    private bool IsKnownPresent(IOperation existing) =>
        ValueNullness.Unconverted(existing) is ILocalReferenceOperation local
        && NullStateAt(local.Local, root, local.Syntax.SpanStart) == NullState.Present;

    /// <summary>制御フローを取得できない local の直前定義値検索</summary>
    /// <param name="local">定義を探す local symbol</param>
    /// <param name="beforePosition">探索を打ち切る構文位置</param>
    /// <returns>直前に代入された delegate 値</returns>
    private IReadOnlyList<IOperation> LastLocalDefinition(ILocalSymbol local, int beforePosition)
    {
        var finder = new LocalDefinitionFinder(local, beforePosition);
        finder.Visit(root);
        return finder.Value is { } value ? [value] : [];
    }
}
