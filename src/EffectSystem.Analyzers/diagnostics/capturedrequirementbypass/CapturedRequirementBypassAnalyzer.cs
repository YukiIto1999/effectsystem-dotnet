using System.Collections.Immutable;
using EffectSystem.Analyzers.Facts.RequirementType;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics.CapturedRequirementBypass;
/// <summary>閉包による要求能力迂回の検査</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CapturedRequirementBypassAnalyzer : DiagnosticAnalyzer
{
    /// <summary>閉包による要求能力迂回を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "EFFSYS004",
        title: "要求能力を閉包で捕捉して迂回している",
        messageFormat: "interface 型の依存 {0} を Effect の閉包で捕捉しない。IRequire 能力を型 R に宣言して EffectContext<...>.Access から読む。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    /// <summary>要求能力迂回診断の記述子集合</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>要求能力迂回解析の登録</summary>
    /// <param name="context">解析 action の登録先</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(startContext =>
        {
            var classifier = InterfaceContractClassifier.Create(
                startContext.Compilation);
            var bodyClosure = new RequirementBypassBodyClosure(
                Rule,
                classifier);
            var memberDefinitions = new DelegateMemberDefinitionIndex();
            var worklist = new DelegateBypassWorklist(
                Rule,
                memberDefinitions,
                bodyClosure);
            var operationAnalysis = new RequirementBypassOperationAnalysis(
                Rule,
                bodyClosure,
                worklist);
            startContext.RegisterOperationAction(
                operationAnalysis.AnalyzeAnonymousFunction,
                OperationKind.AnonymousFunction);
            startContext.RegisterOperationAction(
                operationAnalysis.AnalyzeInvocation,
                OperationKind.Invocation);
            startContext.RegisterOperationAction(
                operationAnalysis.AnalyzeMethodReference,
                OperationKind.MethodReference);
            startContext.RegisterOperationAction(
                operationContext =>
                    memberDefinitions.RecordDefinition(
                        operationContext.Operation),
                OperationKind.FieldInitializer,
                OperationKind.PropertyInitializer,
                OperationKind.SimpleAssignment);
            startContext.RegisterOperationBlockAction(bodyClosure.RecordMethodBody);
            startContext.RegisterCompilationEndAction(compilationContext =>
            {
                worklist.ReportDiagnostics(compilationContext);
                bodyClosure.ReportDiagnostics(compilationContext);
            });
        });
    }
}
