using System.Collections.Immutable;
using EffectSystem.Analyzers.Facts;
using EffectSystem.Analyzers.Facts.RequirementType;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics.CapturedRequirementBypass;
/// <summary>クロージャーに捕捉した依存関係によって、<c>Effect</c> の依存関係型を省略していないかの検査</summary>
/// <remarks>Domain および Application のコードで、インターフェース型の値を捕捉した <c>Effect</c> が <c>NoRequirements</c> を使う場合の EFFSYS004 の報告</remarks>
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

    /// <summary>このアナライザーが報告する EFFSYS004 の診断情報の取得</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>匿名関数、メソッド呼び出し、メソッド参照、デリゲート定義に対する解析処理の登録</summary>
    /// <param name="context">解析処理を登録するコンテキスト</param>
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
