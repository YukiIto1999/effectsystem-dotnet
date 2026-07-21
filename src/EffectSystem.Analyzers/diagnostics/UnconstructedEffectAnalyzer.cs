using System.Collections.Immutable;
using EffectSystem.Analyzers.Diagnostics.UnconstructedEffect;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics;
/// <summary>未構築 Effect 値の生成検査</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnconstructedEffectAnalyzer : DiagnosticAnalyzer
{
    /// <summary>未構築 Effect を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "EFFSYS008",
        title: "未構築の Effect を生成している",
        messageFormat: "Effect を default または暗黙の既定値で生成しない。EffectContext の生成関数から構築する。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    /// <summary>未構築 Effect 診断の記述子集合</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>未構築 Effect 解析の登録</summary>
    /// <param name="context">解析 action の登録先</param>
    public override void Initialize(AnalysisContext context)
    {
        var directAnalysis = new DirectUnconstructedEffectAnalysis(Rule);
        var memberAnalysis = new UninitializedEffectMemberAnalysis(Rule);
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(directAnalysis.AnalyzeObjectCreation, OperationKind.ObjectCreation);
        context.RegisterOperationAction(directAnalysis.AnalyzeDefaultValue, OperationKind.DefaultValue);
        context.RegisterOperationAction(directAnalysis.AnalyzeArrayCreation, OperationKind.ArrayCreation);
        context.RegisterSymbolAction(
            memberAnalysis.AnalyzeUninitializedEffectMember,
            SymbolKind.Field,
            SymbolKind.Property);
        context.RegisterCompilationStartAction(startContext =>
        {
            var genericDefaultUses = new GenericDefaultUseAnalysis(Rule);
            startContext.RegisterOperationAction(
                genericDefaultUses.RecordInvocation,
                OperationKind.Invocation);
            startContext.RegisterOperationAction(
                genericDefaultUses.RecordPropertyReference,
                OperationKind.PropertyReference);
            startContext.RegisterOperationAction(
                memberAnalysis.AnalyzeFieldReference,
                OperationKind.FieldReference);
            startContext.RegisterOperationBlockAction(genericDefaultUses.RecordMethodBody);
            startContext.RegisterCompilationEndAction(genericDefaultUses.ReportDiagnostics);
        });
    }
}
