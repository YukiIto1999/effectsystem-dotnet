using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>時刻、乱数、入出力、外部通信などの副作用を、Domain および Application のコードから直接実行していないかの検査</summary>
/// <remarks>対象となるメソッド、プロパティ、フィールド、イベント、コンストラクターの使用への EFFSYS001 の報告</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PrimitiveEffectCallAnalyzer : DiagnosticAnalyzer
{
    /// <summary>副作用の直接実行を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "EFFSYS001",
        title: "純粋核で原始効果を直に呼んでいる",
        messageFormat: "{0} を domain と application で直に使わない。要求能力を経由する。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd
    );

    /// <summary>このアナライザーが報告する EFFSYS001 の診断情報の取得</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>副作用を直接実行する操作に対する解析処理の登録</summary>
    /// <param name="context">解析処理を登録するコンテキスト</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(startContext =>
        {
            var mutableGlobals = new MutableGlobalCompilationState(startContext.Compilation);
            var operationAnalyzer = new PrimitiveEffectOperationAnalyzer(Rule, mutableGlobals);
            startContext.RegisterOperationAction(
                operationAnalyzer.AnalyzeInvocation,
                OperationKind.Invocation
            );
            startContext.RegisterOperationAction(
                operationAnalyzer.AnalyzeMethodReference,
                OperationKind.MethodReference
            );
            startContext.RegisterOperationAction(
                operationAnalyzer.AnalyzePropertyReference,
                OperationKind.PropertyReference
            );
            startContext.RegisterOperationAction(
                operationAnalyzer.AnalyzeFieldReference,
                OperationKind.FieldReference
            );
            startContext.RegisterOperationAction(
                operationAnalyzer.AnalyzeEventAssignment,
                OperationKind.EventAssignment
            );
            startContext.RegisterOperationAction(
                operationAnalyzer.AnalyzeObjectCreation,
                OperationKind.ObjectCreation
            );
            startContext.RegisterOperationAction(
                mutableGlobals.RecordFrozenJsonOptionsPublisher,
                OperationKind.FieldInitializer,
                OperationKind.PropertyInitializer
            );
            startContext.RegisterCompilationEndAction(compilationContext =>
                mutableGlobals.ReportDiagnostics(compilationContext, Rule)
            );
        });
    }
}
