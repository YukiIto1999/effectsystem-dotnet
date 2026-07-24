using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using static EffectSystem.Analyzers.Facts.AnalyzerScope;

namespace EffectSystem.Analyzers.Diagnostics.RequirementInclusion;

/// <summary>型変換によって未宣言の依存関係を取得した箇所へ診断を報告する</summary>
/// <param name="rule">宣言していない依存関係の使用に対する診断規則</param>
internal sealed class CapabilityEscalationReporter(DiagnosticDescriptor rule)
{
    /// <summary>未宣言能力への昇格が成立する位置への診断追加</summary>
    /// <param name="context">診断を追加する解析文脈</param>
    /// <param name="source">変換元の型</param>
    /// <param name="target">変換先の型</param>
    /// <param name="runtimeErased">runtime 型を経由していれば true</param>
    /// <param name="location">診断位置</param>
    internal void Report(
        OperationAnalysisContext context,
        ITypeSymbol? source,
        ITypeSymbol? target,
        bool runtimeErased,
        Location location)
    {
        if (!IsPureCore(NamespaceOf(context)) ||
            !CapabilityEscalationMatcher.IsCapabilityEscalation(
                source,
                target,
                runtimeErased,
                context.Compilation))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            rule,
            location,
            source!.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            target!.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
    }
}
