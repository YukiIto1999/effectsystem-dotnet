using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;

namespace EffectSystem.Analyzers.Diagnostics.UnconstructedEffect;

/// <summary>未構築 Effect の直接生成解析</summary>
/// <param name="rule">未構築 Effect 診断の記述子</param>
internal sealed class DirectUnconstructedEffectAnalysis(DiagnosticDescriptor rule)
{
    /// <summary>暗黙の parameterless constructor による Effect 生成の検査</summary>
    /// <param name="context">object creation operation の解析文脈</param>
    internal void AnalyzeObjectCreation(OperationAnalysisContext context)
    {
        var creation = (IObjectCreationOperation)context.Operation;
        if (IsEffectType(creation.Type) &&
            creation.Arguments.IsEmpty &&
            (creation.Constructor is null || creation.Constructor.IsImplicitlyDeclared))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                rule,
                creation.Syntax.GetLocation()));
        }
    }

    /// <summary>default 式による Effect 生成の検査</summary>
    /// <param name="context">default value operation の解析文脈</param>
    internal void AnalyzeDefaultValue(OperationAnalysisContext context)
    {
        var value = (IDefaultValueOperation)context.Operation;
        if (IsEffectType(value.Type))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                rule,
                value.Syntax.GetLocation()));
        }
    }

    /// <summary>要素を初期化しない Effect 配列生成の検査</summary>
    /// <param name="context">array creation operation の解析文脈</param>
    internal void AnalyzeArrayCreation(OperationAnalysisContext context)
    {
        var creation = (IArrayCreationOperation)context.Operation;
        if (UnconstructedEffectArrayClassifier.IsUninitializedEffectArray(creation))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                rule,
                creation.Syntax.GetLocation()));
        }
    }
}
