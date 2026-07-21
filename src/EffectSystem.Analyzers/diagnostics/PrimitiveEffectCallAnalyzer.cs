using System.Collections.Immutable;
using EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics;
/// <summary>純粋核における原始効果の直接使用検査</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PrimitiveEffectCallAnalyzer : DiagnosticAnalyzer
{
    /// <summary>原始効果の直接使用を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "EFFSYS001",
        title: "純粋核で原始効果を直に呼んでいる",
        messageFormat: "{0} を domain と application で直に使わない。要求能力を経由する。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    /// <summary>原始効果診断の記述子集合</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>原始効果解析の登録</summary>
    /// <param name="context">解析 action の登録先</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(startContext =>
        {
            var mutableGlobals = new MutableGlobalCompilationState(startContext.Compilation);
            var operationAnalyzer = new PrimitiveEffectOperationAnalyzer(Rule, mutableGlobals);
            startContext.RegisterOperationAction(operationAnalyzer.AnalyzeInvocation, OperationKind.Invocation);
            startContext.RegisterOperationAction(operationAnalyzer.AnalyzeMethodReference, OperationKind.MethodReference);
            startContext.RegisterOperationAction(operationAnalyzer.AnalyzePropertyReference, OperationKind.PropertyReference);
            startContext.RegisterOperationAction(operationAnalyzer.AnalyzeFieldReference, OperationKind.FieldReference);
            startContext.RegisterOperationAction(operationAnalyzer.AnalyzeEventAssignment, OperationKind.EventAssignment);
            startContext.RegisterOperationAction(operationAnalyzer.AnalyzeObjectCreation, OperationKind.ObjectCreation);
            startContext.RegisterOperationAction(
                mutableGlobals.RecordFrozenJsonOptionsPublisher,
                OperationKind.FieldInitializer,
                OperationKind.PropertyInitializer);
            startContext.RegisterCompilationEndAction(
                compilationContext => mutableGlobals.ReportDiagnostics(compilationContext, Rule));
        });
    }
}
