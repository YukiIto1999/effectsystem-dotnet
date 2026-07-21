using System.Collections.Immutable;
using EffectSystem.Analyzers.Diagnostics.RequirementInclusion;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics;
/// <summary>要求能力の不正な包含拡張検査</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RequirementInclusionAnalyzer : DiagnosticAnalyzer
{
    /// <summary>未宣言能力への拡張を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "EFFSYS003",
        title: "効果の要求能力を実行時の型変換で広げている",
        messageFormat: "要求能力 {0} を {1} として扱わない。外側の R に必要な IRequire 能力を宣言する。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://learn.microsoft.com/dotnet/csharp/programming-guide/generics/constraints-on-type-parameters",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    /// <summary>要求能力包含診断の記述子集合</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>要求能力包含解析の登録</summary>
    /// <param name="context">解析 action の登録先</param>
    public override void Initialize(AnalysisContext context)
    {
        var capabilityEscalation = new CapabilityEscalationOperationAnalysis(Rule);
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(capabilityEscalation.AnalyzeConversion, OperationKind.Conversion);
        context.RegisterOperationAction(capabilityEscalation.AnalyzeIsType, OperationKind.IsType);
        context.RegisterOperationAction(capabilityEscalation.AnalyzeIsPattern, OperationKind.IsPattern);
        context.RegisterOperationAction(
            capabilityEscalation.AnalyzeSwitchExpressionArm,
            OperationKind.SwitchExpressionArm);
        context.RegisterOperationAction(
            capabilityEscalation.AnalyzeSwitchStatement,
            OperationKind.Switch);
        context.RegisterCompilationStartAction(startContext =>
        {
            var bindAnalysis = new BindRequirementAnalysis(Rule);
            var accessAnalysis = new AccessCallbackAnalysis(Rule);
            startContext.RegisterOperationAction(operationContext =>
            {
                bindAnalysis.AnalyzeAnonymousFunction(operationContext);
                accessAnalysis.AnalyzeAnonymousFunction(operationContext);
            }, OperationKind.AnonymousFunction);
            startContext.RegisterOperationAction(
                bindAnalysis.AnalyzeMethodReference,
                OperationKind.MethodReference);
            startContext.RegisterOperationBlockAction(bindAnalysis.RecordMethodBody);
            startContext.RegisterCompilationEndAction(bindAnalysis.ReportDiagnostics);
        });
    }
}
