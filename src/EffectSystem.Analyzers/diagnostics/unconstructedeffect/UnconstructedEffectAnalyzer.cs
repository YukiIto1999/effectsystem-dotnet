using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics.UnconstructedEffect;

/// <summary>実行関数が設定されていない <c>Effect</c> が作られるコードの検査</summary>
/// <remarks><c>default</c>、引数なしの値型作成、配列の既定要素、未初期化のフィールドやプロパティ、同じコンパイル内のジェネリックな初期化経路への EFFSYS008 の報告</remarks>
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
        customTags: WellKnownDiagnosticTags.CompilationEnd
    );

    /// <summary>このアナライザーが報告する EFFSYS008 の診断情報の取得</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>既定値の生成、配列作成、メンバー初期化、ジェネリックな値の流れに対する解析処理の登録</summary>
    /// <param name="context">解析処理を登録するコンテキスト</param>
    public override void Initialize(AnalysisContext context)
    {
        var directAnalysis = new DirectUnconstructedEffectAnalysis(Rule);
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(
            directAnalysis.AnalyzeObjectCreation,
            OperationKind.ObjectCreation
        );
        context.RegisterOperationAction(
            directAnalysis.AnalyzeDefaultValue,
            OperationKind.DefaultValue
        );
        context.RegisterOperationAction(
            directAnalysis.AnalyzeArrayCreation,
            OperationKind.ArrayCreation
        );
        context.RegisterCompilationStartAction(startContext =>
        {
            var initialization = new ConstructorInitialization(
                startContext.Compilation,
                startContext.CancellationToken
            );
            var memberAnalysis = new UninitializedEffectMemberAnalysis(Rule, initialization);
            startContext.RegisterSymbolAction(
                memberAnalysis.AnalyzeUninitializedEffectMember,
                SymbolKind.Field,
                SymbolKind.Property
            );
            var genericDefaultUses = new GenericDefaultUseAnalysis(Rule, initialization);
            startContext.RegisterOperationAction(
                genericDefaultUses.RecordInvocation,
                OperationKind.Invocation
            );
            startContext.RegisterOperationAction(
                genericDefaultUses.RecordPropertyReference,
                OperationKind.PropertyReference
            );
            startContext.RegisterOperationAction(
                memberAnalysis.AnalyzeFieldReference,
                OperationKind.FieldReference
            );
            startContext.RegisterOperationBlockAction(genericDefaultUses.RecordMethodBody);
            startContext.RegisterCompilationEndAction(genericDefaultUses.ReportDiagnostics);
        });
    }
}
