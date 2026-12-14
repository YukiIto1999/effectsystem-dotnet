using System.Collections.Concurrent;
using EffectSystem.Analyzers.Facts.RequirementType;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.AnalyzerScope;
using static EffectSystem.Analyzers.Facts.CapabilityMaterialFacts;
using static EffectSystem.Analyzers.Facts.EffectDelegateFacts;

namespace EffectSystem.Analyzers.Diagnostics.CapabilityMaterial;

/// <summary>依存関係を提供する値を受け取るパターンと宣言式の解析</summary>
/// <param name="candidates">宣言候補の追加先</param>
/// <param name="classifier">compilation 固有の契約 classifier</param>
internal sealed class CapabilityMaterialBindingAnalysis(
    ConcurrentQueue<CapabilityMaterialCandidate> candidates,
    InterfaceContractClassifier classifier
)
{
    /// <summary>pattern 宣言候補の記録</summary>
    /// <param name="context">pattern operation の解析文脈</param>
    internal void RecordPattern(OperationAnalysisContext context)
    {
        var operation = context.Operation;
        var local = DeclaredPatternLocal(operation);
        if (
            local is null
            || !IsPureCore(NamespaceOf(context))
            || !IsCapabilityMaterialType(local.Type, classifier)
            || IsSanctionedCapabilityMaterial(local, local.Type, classifier)
        )
        {
            return;
        }

        candidates.Enqueue(
            new CapabilityMaterialCandidate(
                local,
                local.Type,
                local.Locations.FirstOrDefault(candidate => candidate.IsInSource)
                    ?? operation.Syntax.GetLocation(),
                "local",
                PatternInput(operation)
            )
        );
    }

    /// <summary>declaration expression 候補の記録</summary>
    /// <param name="context">declaration expression operation の解析文脈</param>
    internal void RecordDeclarationExpression(OperationAnalysisContext context)
    {
        var operation = (IDeclarationExpressionOperation)context.Operation;
        if (!IsPureCore(NamespaceOf(context)))
            return;

        var collector = new DeclaredLocalCollector();
        collector.Visit(operation.Expression);
        foreach (var local in collector.Locals)
        {
            if (
                !IsCapabilityMaterialType(local.Type, classifier)
                || IsSanctionedCapabilityMaterial(local, local.Type, classifier)
            )
            {
                continue;
            }

            var location =
                local.Locations.FirstOrDefault(candidate => candidate.IsInSource)
                ?? operation.Syntax.GetLocation();
            candidates.Enqueue(
                new CapabilityMaterialCandidate(
                    local,
                    local.Type,
                    location,
                    "local",
                    DeclarationExpressionInput(operation),
                    RequireCompatibleSource: !IsOutDeclaration(operation)
                )
            );
        }
    }

    /// <summary>out declaration の判定</summary>
    /// <param name="declaration">判定する declaration expression</param>
    /// <returns>argument 内の宣言なら true</returns>
    private static bool IsOutDeclaration(IDeclarationExpressionOperation declaration)
    {
        for (
            IOperation? current = declaration.Parent;
            current is not null;
            current = current.Parent
        )
        {
            if (current is IArgumentOperation)
                return true;
            if (current is IDeconstructionAssignmentOperation)
                return false;
        }

        return false;
    }

    /// <summary>declaration expression の由来入力解決</summary>
    /// <param name="declaration">由来を解決する declaration expression</param>
    /// <returns>binding の由来値</returns>
    private static IOperation? DeclarationExpressionInput(
        IDeclarationExpressionOperation declaration
    )
    {
        for (
            IOperation? current = declaration.Parent;
            current is not null;
            current = current.Parent
        )
        {
            if (current is IArgumentOperation { Parent: IInvocationOperation invocation })
            {
                return invocation.Instance;
            }

            if (current is IDeconstructionAssignmentOperation deconstruction)
                return deconstruction.Value;
        }

        return null;
    }

    /// <summary>pattern の由来入力解決</summary>
    /// <param name="pattern">由来を解決する pattern operation</param>
    /// <returns>pattern 適用対象の値</returns>
    private static IOperation? PatternInput(IOperation pattern)
    {
        for (IOperation? current = pattern.Parent; current is not null; current = current.Parent)
        {
            if (current is IIsPatternOperation isPattern)
                return isPattern.Value;
            if (current is ISwitchOperation switchOperation)
                return switchOperation.Value;
            if (current is ISwitchExpressionOperation switchExpression)
                return switchExpression.Value;
        }

        return null;
    }
}
