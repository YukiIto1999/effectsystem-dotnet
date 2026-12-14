using System.Linq;
using EffectSystem.Analyzers.Facts.RequirementType;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.AnalyzerScope;

namespace EffectSystem.Analyzers.Diagnostics.RequirementInclusion;

/// <summary>局所的な要求能力昇格操作の解析</summary>
/// <param name="rule">宣言していない依存関係の使用に対する診断規則</param>
/// <param name="classifier">compilation 固有の契約 classifier</param>
internal sealed class CapabilityEscalationOperationAnalysis(
    DiagnosticDescriptor rule,
    InterfaceContractClassifier classifier
)
{
    /// <summary>能力昇格と判定された operation の診断器</summary>
    private readonly CapabilityEscalationReporter _reporter = new(rule, classifier);

    /// <summary>conversion による能力昇格の検査</summary>
    /// <param name="context">conversion operation の解析文脈</param>
    internal void AnalyzeConversion(OperationAnalysisContext context)
    {
        var conversion = (IConversionOperation)context.Operation;
        if (
            !conversion.Conversion.Exists
            || (conversion.IsImplicit && !conversion.Conversion.IsImplicit)
            || !IsPureCore(NamespaceOf(context))
        )
            return;
        var source = CapabilityEscalationMatcher.CapabilitySource(conversion.Operand);
        _reporter.Report(
            context,
            source.Type,
            conversion.Type,
            source.RuntimeErased,
            conversion.Syntax.GetLocation()
        );
    }

    /// <summary>is type による能力昇格の検査</summary>
    /// <param name="context">is type operation の解析文脈</param>
    internal void AnalyzeIsType(OperationAnalysisContext context)
    {
        var operation = (IIsTypeOperation)context.Operation;
        var source = CapabilityEscalationMatcher.CapabilitySource(operation.ValueOperand);
        _reporter.Report(
            context,
            source.Type,
            operation.TypeOperand,
            source.RuntimeErased,
            operation.Syntax.GetLocation()
        );
    }

    /// <summary>is pattern による能力昇格の検査</summary>
    /// <param name="context">is pattern operation の解析文脈</param>
    internal void AnalyzeIsPattern(OperationAnalysisContext context)
    {
        var operation = (IIsPatternOperation)context.Operation;
        var source = CapabilityEscalationMatcher.CapabilitySource(operation.Value);
        var target = CapabilityEscalationMatcher.FindEscalatedPatternTarget(
            source.Type,
            source.RuntimeErased,
            operation.Pattern,
            context.Compilation,
            classifier
        );
        _reporter.Report(
            context,
            source.Type,
            target,
            source.RuntimeErased,
            operation.Syntax.GetLocation()
        );
    }

    /// <summary>switch expression arm の pattern による能力昇格検査</summary>
    /// <param name="context">switch expression arm の解析文脈</param>
    internal void AnalyzeSwitchExpressionArm(OperationAnalysisContext context)
    {
        var arm = (ISwitchExpressionArmOperation)context.Operation;
        if (arm.Parent is not ISwitchExpressionOperation switchExpression)
            return;

        var source = CapabilityEscalationMatcher.CapabilitySource(switchExpression.Value);
        var target = CapabilityEscalationMatcher.FindEscalatedPatternTarget(
            source.Type,
            source.RuntimeErased,
            arm.Pattern,
            context.Compilation,
            classifier
        );
        _reporter.Report(
            context,
            source.Type,
            target,
            source.RuntimeErased,
            arm.Pattern.Syntax.GetLocation()
        );
    }

    /// <summary>switch statement の case pattern による能力昇格検査</summary>
    /// <param name="context">switch operation の解析文脈</param>
    internal void AnalyzeSwitchStatement(OperationAnalysisContext context)
    {
        var statement = (ISwitchOperation)context.Operation;
        var source = CapabilityEscalationMatcher.CapabilitySource(statement.Value);
        foreach (var @case in statement.Cases)
        {
            foreach (
                var pattern in @case
                    .Clauses.OfType<IPatternCaseClauseOperation>()
                    .Select(clause => clause.Pattern)
            )
            {
                if (CapabilityPatternMaterialMatcher.ContainsDeclaredMaterial(pattern, classifier))
                    continue;

                var target = CapabilityEscalationMatcher.FindEscalatedPatternTarget(
                    source.Type,
                    source.RuntimeErased,
                    pattern,
                    context.Compilation,
                    classifier
                );
                _reporter.Report(
                    context,
                    source.Type,
                    target,
                    source.RuntimeErased,
                    pattern.Syntax.GetLocation()
                );
            }
        }
    }
}
