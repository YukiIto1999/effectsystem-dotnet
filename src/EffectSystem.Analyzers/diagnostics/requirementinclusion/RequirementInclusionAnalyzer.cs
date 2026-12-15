using System.Collections.Immutable;
using EffectSystem.Analyzers.Facts.RequirementType;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics.RequirementInclusion;

/// <summary><c>Effect</c> が宣言していない依存関係を、型変換や合成によって追加していないかの検査</summary>
/// <remarks>依存関係型の変換、型パターン、<c>Bind</c>、<c>Access</c> の経路を解析し、外側の <c>Effect</c> が必要な依存関係を宣言していない場合の EFFSYS003 の報告</remarks>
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
        customTags: WellKnownDiagnosticTags.CompilationEnd
    );

    /// <summary>このアナライザーが報告する EFFSYS003 の診断情報の取得</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>型変換、型パターン、匿名関数、メソッド参照に対する解析処理の登録</summary>
    /// <param name="context">解析処理を登録するコンテキスト</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(startContext =>
        {
            var classifier = InterfaceContractClassifier.Create(startContext.Compilation);
            var capabilityEscalation = new CapabilityEscalationOperationAnalysis(Rule, classifier);
            var bindAnalysis = new BindRequirementAnalysis(Rule);
            var accessAnalysis = new AccessCallbackAnalysis(Rule, classifier);
            startContext.RegisterOperationAction(
                capabilityEscalation.AnalyzeConversion,
                OperationKind.Conversion
            );
            startContext.RegisterOperationAction(
                capabilityEscalation.AnalyzeIsType,
                OperationKind.IsType
            );
            startContext.RegisterOperationAction(
                capabilityEscalation.AnalyzeIsPattern,
                OperationKind.IsPattern
            );
            startContext.RegisterOperationAction(
                capabilityEscalation.AnalyzeSwitchExpressionArm,
                OperationKind.SwitchExpressionArm
            );
            startContext.RegisterOperationAction(
                capabilityEscalation.AnalyzeSwitchStatement,
                OperationKind.Switch
            );
            startContext.RegisterOperationAction(
                operationContext =>
                {
                    bindAnalysis.AnalyzeAnonymousFunction(operationContext);
                    accessAnalysis.AnalyzeAnonymousFunction(operationContext);
                },
                OperationKind.AnonymousFunction
            );
            startContext.RegisterOperationAction(
                bindAnalysis.AnalyzeMethodReference,
                OperationKind.MethodReference
            );
            startContext.RegisterOperationBlockAction(bindAnalysis.RecordMethodBody);
            startContext.RegisterCompilationEndAction(bindAnalysis.ReportDiagnostics);
        });
    }
}
