using EffectSystem.Analyzers.Facts.RequirementType;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.AnalyzerScope;
using static EffectSystem.Analyzers.Facts.EffectOperationFacts;

namespace EffectSystem.Analyzers.Diagnostics.RequirementInclusion;

/// <summary>Access コールバック入口の解析</summary>
/// <param name="rule">宣言していない依存関係の使用に対する診断規則</param>
/// <param name="classifier">compilation 固有の契約 classifier</param>
internal sealed class AccessCallbackAnalysis(
    DiagnosticDescriptor rule,
    InterfaceContractClassifier classifier
)
{
    /// <summary>Access コールバック返却値にある要求能力昇格の検査</summary>
    /// <param name="context">anonymous function operation の解析文脈</param>
    internal void AnalyzeAnonymousFunction(OperationAnalysisContext context)
    {
        var function = (IAnonymousFunctionOperation)context.Operation;
        var invocation = AssociatedInvocation(function);
        if (invocation is null)
            return;
        if (IsEffectAccessInvocation(invocation) && function.Symbol.Parameters.Length > 0)
        {
            var requirements = function.Symbol.Parameters[0];
            var walker = new AccessReturnExpressionWalker(
                context.GetControlFlowGraph(),
                requirements,
                IsPureCore(NamespaceOf(context)),
                classifier,
                (operation, escalatedRequirements) =>
                    context.ReportDiagnostic(
                        Diagnostic.Create(
                            rule,
                            operation.Syntax.GetLocation(),
                            requirements.Type.ToDisplayString(
                                SymbolDisplayFormat.MinimallyQualifiedFormat
                            ),
                            escalatedRequirements
                        )
                    )
            );
            walker.Visit(function.Body);
        }
    }
}
