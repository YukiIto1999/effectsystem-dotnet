using System.Collections.Concurrent;
using System.Collections.Generic;
using EffectSystem.Analyzers.Facts.RequirementType;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using static EffectSystem.Analyzers.Facts.RequirementType.RequirementTypeFacts;

namespace EffectSystem.Analyzers.Diagnostics.CapabilityMaterial;

/// <summary>依存関係を提供する値の保持に対する診断の報告</summary>
/// <param name="rule">報告する診断規則</param>
/// <param name="candidates">報告候補の一覧</param>
/// <param name="callbacks">Effect 由来 callback method の索引</param>
/// <param name="classifier">compilation 固有の契約 classifier</param>
internal sealed class CapabilityMaterialDiagnosticReporter(
    DiagnosticDescriptor rule,
    ConcurrentQueue<CapabilityMaterialCandidate> candidates,
    EffectDerivedCallbackIndex callbacks,
    InterfaceContractClassifier classifier
)
{
    /// <summary>許可されていない宣言の抽出と診断の報告</summary>
    /// <param name="context">compilation 終了時の解析文脈</param>
    internal void ReportDiagnostics(CompilationAnalysisContext context)
    {
        foreach (var candidate in candidates)
        {
            if (
                IsCapabilityContract(candidate.Type, classifier)
                && candidate.Symbol is IParameterSymbol parameter
                && callbacks.IsEffectDerivedParameter(parameter)
            )
            {
                continue;
            }

            if (
                IsCapabilityContract(candidate.Type, classifier)
                && candidate.Symbol is ILocalSymbol
                && candidate.Initializer is { } initializer
                && callbacks.IsEffectDerivedValue(
                    initializer,
                    candidate.Type,
                    candidate.RequireCompatibleSource,
                    new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default)
                )
            )
            {
                continue;
            }

            context.ReportDiagnostic(
                Diagnostic.Create(
                    rule,
                    candidate.Location,
                    candidate.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                    candidate.DeclarationKind
                )
            );
        }
    }
}
