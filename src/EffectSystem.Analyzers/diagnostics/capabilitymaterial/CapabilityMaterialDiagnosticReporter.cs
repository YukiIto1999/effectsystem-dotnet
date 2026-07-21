using System.Collections.Concurrent;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using static EffectSystem.Analyzers.Facts.RequirementTypeFacts;

namespace EffectSystem.Analyzers.Diagnostics.CapabilityMaterial;

/// <summary>能力 material 診断の報告器</summary>
/// <param name="rule">能力 material 診断の記述子</param>
/// <param name="candidates">報告候補の一覧</param>
/// <param name="callbacks">Effect 由来 callback method の索引</param>
internal sealed class CapabilityMaterialDiagnosticReporter(
    DiagnosticDescriptor rule,
    ConcurrentQueue<CapabilityMaterialCandidate> candidates,
    EffectDerivedCallbackIndex callbacks)
{
    /// <summary>能力 material 診断の報告</summary>
    /// <param name="context">compilation 終了時の解析文脈</param>
    internal void ReportDiagnostics(CompilationAnalysisContext context)
    {
        foreach (var candidate in candidates)
        {
            if (IsDependencyInterface(candidate.Type) &&
                candidate.Symbol is IParameterSymbol parameter &&
                callbacks.IsEffectDerivedParameter(parameter))
            {
                continue;
            }

            if (IsDependencyInterface(candidate.Type) &&
                candidate.Symbol is ILocalSymbol &&
                candidate.Initializer is { } initializer &&
                callbacks.IsEffectDerivedValue(
                    initializer,
                    candidate.Type,
                    candidate.RequireCompatibleSource,
                    new HashSet<ILocalSymbol>(
                        SymbolEqualityComparer.Default)))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                rule,
                candidate.Location,
                candidate.Type.ToDisplayString(
                    SymbolDisplayFormat.MinimallyQualifiedFormat),
                candidate.DeclarationKind));
        }
    }
}
