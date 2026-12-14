using System;
using System.Collections.Generic;
using EffectSystem.Analyzers.Facts.RequirementType;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;
using static EffectSystem.Analyzers.Facts.LocalValueFlow.LocalValueFlowFacts;
using static EffectSystem.Analyzers.Facts.RequirementType.RequirementTypeFacts;

namespace EffectSystem.Analyzers.Diagnostics.RequirementInclusion;

/// <summary>Access 返却式の要求能力昇格走査器</summary>
/// <param name="controlFlowGraph">検査対象の制御フロー</param>
/// <param name="requirements">効果が受け取る要求能力</param>
/// <param name="suppressSourceAnchoredConversions">局所変換との重複抑止</param>
/// <param name="classifier">compilation 固有の契約 classifier</param>
/// <param name="report">要求能力の昇格を報告する処理</param>
internal sealed class AccessReturnExpressionWalker(
    ControlFlowGraph controlFlowGraph,
    IParameterSymbol requirements,
    bool suppressSourceAnchoredConversions,
    InterfaceContractClassifier classifier,
    Action<IOperation, string> report
) : OperationWalker
{
    /// <summary>同じ構文位置に対する重複診断の抑止集合</summary>
    private readonly HashSet<int> _reportedPositions = [];

    /// <summary>返却値から展開済みの Effect local 集合</summary>
    private readonly HashSet<ILocalSymbol> _returnedLocals = new(SymbolEqualityComparer.Default);

    /// <summary>要求能力 parameter からの値由来を解決する追跡器</summary>
    private readonly RequirementsParameterProvenance _provenance = new(
        controlFlowGraph,
        requirements
    );

    /// <summary>返却式の内部だけを検査するための走査状態</summary>
    private bool _insideReturnedValue;

    /// <summary>Access コールバックの返却式に限定した走査開始</summary>
    /// <param name="operation">return operation</param>
    public override void VisitReturn(IReturnOperation operation)
    {
        if (_insideReturnedValue)
        {
            base.VisitReturn(operation);
            return;
        }

        if (operation.ReturnedValue is null)
            return;

        _insideReturnedValue = true;
        _returnedLocals.Clear();
        Visit(operation.ReturnedValue);
        _insideReturnedValue = false;
    }

    /// <summary>未宣言能力を提供する property access の検査</summary>
    /// <param name="operation">property reference operation</param>
    public override void VisitPropertyReference(IPropertyReferenceOperation operation)
    {
        if (
            _insideReturnedValue
            && operation.Instance is not null
            && IsEffectRequirementsType(operation.Property.ContainingType)
            && _provenance.TryFindEscalation(
                operation.Instance,
                operation.Property.ContainingType,
                out var escalation,
                out var escalatedRequirements
            )
        )
        {
            ReportOnce(
                escalation,
                escalatedRequirements.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
            );
        }

        base.VisitPropertyReference(operation);
    }

    /// <summary>静的要求面にない dynamic member access の検査</summary>
    /// <param name="operation">dynamic member reference operation</param>
    public override void VisitDynamicMemberReference(IDynamicMemberReferenceOperation operation)
    {
        if (
            _insideReturnedValue
            && operation.Instance is { } instance
            && !StaticallyProvidesMember(requirements.Type, operation.MemberName)
            && _provenance.ReferencesRequirementsValue(instance)
        )
        {
            ReportOnce(operation, "dynamic." + operation.MemberName);
        }

        base.VisitDynamicMemberReference(operation);
    }

    /// <summary>返却された Effect local の到達定義値展開</summary>
    /// <param name="operation">local reference operation</param>
    public override void VisitLocalReference(ILocalReferenceOperation operation)
    {
        if (
            _insideReturnedValue
            && IsEffectType(operation.Local.Type)
            && _returnedLocals.Add(operation.Local)
        )
        {
            foreach (
                var value in ReachingLocalValues(
                    operation.Local,
                    controlFlowGraph,
                    operation.Syntax.SpanStart
                )
            )
            {
                Visit(value);
            }
        }

        base.VisitLocalReference(operation);
    }

    /// <summary>返却値内に現れる匿名関数だけへの走査制限</summary>
    /// <param name="operation">anonymous function operation</param>
    public override void VisitAnonymousFunction(IAnonymousFunctionOperation operation)
    {
        if (_insideReturnedValue)
            base.VisitAnonymousFunction(operation);
    }

    /// <summary>返却値内に現れる local function だけへの走査制限</summary>
    /// <param name="operation">local function operation</param>
    public override void VisitLocalFunction(ILocalFunctionOperation operation)
    {
        if (_insideReturnedValue)
            base.VisitLocalFunction(operation);
    }

    /// <summary>局所規則と重複しない構文位置への昇格報告</summary>
    /// <param name="operation">要求能力を昇格した operation</param>
    /// <param name="escalatedRequirements">診断に表示する昇格先</param>
    private void ReportOnce(IOperation operation, string escalatedRequirements)
    {
        if (suppressSourceAnchoredConversions && IsSourceAnchoredEscalation(operation))
        {
            return;
        }

        if (_reportedPositions.Add(operation.Syntax.SpanStart))
            report(operation, escalatedRequirements);
    }

    /// <summary>局所 operation 規則が直接検出する昇格かの判定</summary>
    /// <param name="operation">由来を調べる operation</param>
    /// <returns>局所規則で診断される昇格なら true</returns>
    private bool IsSourceAnchoredEscalation(IOperation operation)
    {
        switch (operation)
        {
            case IConversionOperation conversion:
                var conversionSource = CapabilityEscalationMatcher.CapabilitySource(
                    conversion.Operand
                );
                return CapabilityEscalationMatcher.IsCapabilityEscalation(
                    conversionSource.Type,
                    conversion.Type,
                    conversionSource.RuntimeErased,
                    compilation: null,
                    classifier: classifier
                );
            case IIsPatternOperation isPattern:
                var patternSource = CapabilityEscalationMatcher.CapabilitySource(isPattern.Value);
                return CapabilityEscalationMatcher.FindEscalatedPatternTarget(
                    patternSource.Type,
                    patternSource.RuntimeErased,
                    isPattern.Pattern,
                    compilation: null,
                    classifier: classifier
                )
                    is not null;
            case IIsTypeOperation isType:
                var typeSource = CapabilityEscalationMatcher.CapabilitySource(isType.ValueOperand);
                return CapabilityEscalationMatcher.IsCapabilityEscalation(
                    typeSource.Type,
                    isType.TypeOperand,
                    typeSource.RuntimeErased,
                    compilation: null,
                    classifier: classifier
                );
            default:
                return false;
        }
    }
}
