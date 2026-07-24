using System.Collections.Generic;
using EffectSystem.Analyzers.Facts.LocalValueFlow;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.EffectOperationFacts;
using static EffectSystem.Analyzers.Facts.OperationTraversalFacts;
using static EffectSystem.Analyzers.Facts.LocalValueFlow.LocalValueFlowFacts;
using static EffectSystem.Analyzers.Facts.RequirementType.RequirementTypeFacts;
using static EffectSystem.Analyzers.Facts.StorageMutability.StorageMutabilityFacts;

namespace EffectSystem.Analyzers.Diagnostics.RequirementInclusion;

/// <summary>要求能力パラメータ由来値の追跡器</summary>
/// <param name="controlFlowGraph">検査対象の制御フロー</param>
/// <param name="requirements">追跡対象の要求能力パラメータ</param>
internal sealed class RequirementsParameterProvenance(
    ControlFlowGraph controlFlowGraph,
    IParameterSymbol requirements)
{
    /// <summary>要求能力値から未宣言能力へ至る変換の検索</summary>
    /// <param name="operation">由来を調べる operation</param>
    /// <param name="usedRequirement">使用された能力型</param>
    /// <param name="escalation">昇格を生じさせた operation の格納先</param>
    /// <param name="escalatedRequirements">昇格先要求型の格納先</param>
    /// <returns>昇格経路が見つかれば true</returns>
    internal bool TryFindEscalation(
        IOperation operation,
        ITypeSymbol usedRequirement,
        out IOperation escalation,
        out ITypeSymbol escalatedRequirements) =>
        TryFindEscalation(
            operation,
            usedRequirement,
            new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default),
            out escalation,
            out escalatedRequirements);

    /// <summary>operation が要求能力 parameter 由来値を参照するかの判定</summary>
    /// <param name="operation">由来を調べる operation</param>
    /// <returns>要求能力 parameter 由来なら true</returns>
    internal bool ReferencesRequirementsValue(IOperation operation) =>
        ReferencesRequirementsValue(
            operation,
            new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default));

    /// <summary>訪問済み local を引き継ぐ昇格経路の再帰検索</summary>
    /// <param name="operation">由来を調べる operation</param>
    /// <param name="usedRequirement">使用された能力型</param>
    /// <param name="visited">循環を防ぐ訪問済み local 集合</param>
    /// <param name="escalation">昇格を生じさせた operation の格納先</param>
    /// <param name="escalatedRequirements">昇格先要求型の格納先</param>
    /// <returns>昇格経路が見つかれば true</returns>
    private bool TryFindEscalation(
        IOperation operation,
        ITypeSymbol usedRequirement,
        HashSet<ILocalSymbol> visited,
        out IOperation escalation,
        out ITypeSymbol escalatedRequirements)
    {
        operation = UnwrapParentheses(operation);

        if (operation is IConversionOperation conversion)
            return TryFindConversionEscalation(
                conversion,
                usedRequirement,
                visited,
                out escalation,
                out escalatedRequirements);

        if (operation is ILocalReferenceOperation local &&
            visited.Add(local.Local))
        {
            return TryFindLocalEscalation(
                local,
                usedRequirement,
                visited,
                out escalation,
                out escalatedRequirements);
        }

        escalation = null!;
        escalatedRequirements = null!;
        return false;
    }

    /// <summary>conversion から要求能力昇格を特定する処理</summary>
    /// <param name="conversion">検査する conversion operation</param>
    /// <param name="usedRequirement">使用された能力型</param>
    /// <param name="visited">循環を防ぐ訪問済み local 集合</param>
    /// <param name="escalation">昇格を生じさせた operation の格納先</param>
    /// <param name="escalatedRequirements">昇格先要求型の格納先</param>
    /// <returns>昇格経路が見つかれば true</returns>
    private bool TryFindConversionEscalation(
        IConversionOperation conversion,
        ITypeSymbol usedRequirement,
        HashSet<ILocalSymbol> visited,
        out IOperation escalation,
        out ITypeSymbol escalatedRequirements)
    {
        if (conversion.Conversion.Exists &&
            conversion.Type is { } target &&
            IsEffectRequirementsType(target) &&
            StaticallyIncludesRequirement(target, usedRequirement) &&
            ReferencesRequirementsParameter(conversion.Operand) &&
            !StaticallyIncludesRequirement(
                requirements.Type,
                usedRequirement))
        {
            escalation = conversion;
            escalatedRequirements = target;
            return true;
        }

        return TryFindEscalation(
            conversion.Operand,
            usedRequirement,
            visited,
            out escalation,
            out escalatedRequirements);
    }

    /// <summary>local の到達定義値から昇格経路を検索する処理</summary>
    /// <param name="local">由来を調べる local reference</param>
    /// <param name="usedRequirement">使用された能力型</param>
    /// <param name="visited">循環を防ぐ訪問済み local 集合</param>
    /// <param name="escalation">昇格を生じさせた operation の格納先</param>
    /// <param name="escalatedRequirements">昇格先要求型の格納先</param>
    /// <returns>昇格経路が見つかれば true</returns>
    private bool TryFindLocalEscalation(
        ILocalReferenceOperation local,
        ITypeSymbol usedRequirement,
        HashSet<ILocalSymbol> visited,
        out IOperation escalation,
        out ITypeSymbol escalatedRequirements)
    {
        foreach (var value in ReachingLocalValues(
            local.Local,
            controlFlowGraph,
            local.Syntax.SpanStart))
        {
            if (TryFindEscalation(
                value,
                usedRequirement,
                CopyVisitedSymbols(visited),
                out escalation,
                out escalatedRequirements))
            {
                return true;
            }
        }

        return TryFindPatternEscalation(
            local,
            usedRequirement,
            out escalation,
            out escalatedRequirements);
    }

    /// <summary>local を導入した pattern から昇格経路を検索する処理</summary>
    /// <param name="local">由来を調べる local reference</param>
    /// <param name="usedRequirement">使用された能力型</param>
    /// <param name="escalation">昇格を生じさせた operation の格納先</param>
    /// <param name="escalatedRequirements">昇格先要求型の格納先</param>
    /// <returns>昇格経路が見つかれば true</returns>
    private bool TryFindPatternEscalation(
        ILocalReferenceOperation local,
        ITypeSymbol usedRequirement,
        out IOperation escalation,
        out ITypeSymbol escalatedRequirements)
    {
        var pattern = new LocalPatternDefinitionFinder(
            local.Local,
            local.Syntax.SpanStart);
        pattern.Visit(RootOf(local));
        if (pattern.Match is { } match &&
            match.Pattern.NarrowedType is { } narrowedType &&
            StaticallyIncludesRequirement(narrowedType, usedRequirement) &&
            ReferencesRequirementsParameter(match.Value) &&
            !StaticallyIncludesRequirement(
                requirements.Type,
                usedRequirement))
        {
            escalation = match;
            escalatedRequirements = narrowedType;
            return true;
        }

        escalation = null!;
        escalatedRequirements = null!;
        return false;
    }

    /// <summary>local の到達定義を含む要求能力値参照の再帰判定</summary>
    /// <param name="operation">由来を調べる operation</param>
    /// <param name="visited">循環を防ぐ訪問済み local 集合</param>
    /// <returns>要求能力 parameter 由来なら true</returns>
    private bool ReferencesRequirementsValue(
        IOperation operation,
        HashSet<ILocalSymbol> visited)
    {
        operation = UnwrapConversionsAndParentheses(operation);

        if (operation is IParameterReferenceOperation parameter)
        {
            return SymbolEqualityComparer.Default.Equals(
                parameter.Parameter,
                requirements);
        }

        if (operation is not ILocalReferenceOperation local ||
            !visited.Add(local.Local))
        {
            return false;
        }

        return ReachingLocalValues(
                local.Local,
                controlFlowGraph,
                local.Syntax.SpanStart)
            .Any(value =>
                ReferencesRequirementsValue(
                    value,
                    CopyVisitedSymbols(visited)));
    }

    /// <summary>operation が要求能力 parameter を直接参照するかの判定</summary>
    /// <param name="operation">直接参照を調べる operation</param>
    /// <returns>要求能力 parameter の直接参照なら true</returns>
    private bool ReferencesRequirementsParameter(IOperation operation)
    {
        var current = UnwrapConversionsAndParentheses(operation);

        return current is IParameterReferenceOperation reference &&
            SymbolEqualityComparer.Default.Equals(
                reference.Parameter,
                requirements);
    }
}
