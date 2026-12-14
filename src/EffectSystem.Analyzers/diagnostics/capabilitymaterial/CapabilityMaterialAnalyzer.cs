using System.Collections.Concurrent;
using System.Collections.Immutable;
using EffectSystem.Analyzers.Facts.RequirementType;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics.CapabilityMaterial;

/// <summary>依存関係を提供する値や副作用を実行できるデリゲートを、Domain および Application のコードが保持していないかの検査</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CapabilityMaterialAnalyzer : DiagnosticAnalyzer
{
    /// <summary>依存関係を提供する値の保持を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "EFFSYS010",
        title: "純粋核が能力の実体を保持している",
        messageFormat: "能力 material {0} を純粋核の {1} に保持しない。依存は型 R に宣言し、副作用を伴う振る舞いは Effect で返す。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd
    );

    /// <summary>このアナライザーが報告する EFFSYS010 の診断情報の取得</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>フィールド、プロパティ、パラメーター、ローカル変数、パターンに対する解析処理の登録</summary>
    /// <param name="context">解析処理を登録するコンテキスト</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(startContext =>
        {
            var classifier = InterfaceContractClassifier.Create(startContext.Compilation);
            var candidates = new ConcurrentQueue<CapabilityMaterialCandidate>();
            var callbacks = new EffectDerivedCallbackIndex(classifier);
            var declarations = new CapabilityMaterialDeclarationAnalysis(candidates, classifier);
            var bindings = new CapabilityMaterialBindingAnalysis(candidates, classifier);
            var reporter = new CapabilityMaterialDiagnosticReporter(
                Rule,
                candidates,
                callbacks,
                classifier
            );

            startContext.RegisterSymbolAction(
                declarations.RecordSymbol,
                SymbolKind.Field,
                SymbolKind.Property,
                SymbolKind.Parameter
            );
            startContext.RegisterOperationAction(
                declarations.RecordLocal,
                OperationKind.VariableDeclarator
            );
            startContext.RegisterOperationAction(
                bindings.RecordPattern,
                OperationKind.DeclarationPattern,
                OperationKind.RecursivePattern
            );
            startContext.RegisterOperationAction(
                bindings.RecordDeclarationExpression,
                OperationKind.DeclarationExpression
            );
            startContext.RegisterOperationAction(
                operationContext =>
                {
                    callbacks.RecordAnonymousFunction(operationContext);
                    declarations.RecordFunctionParameters(operationContext);
                },
                OperationKind.AnonymousFunction
            );
            startContext.RegisterOperationAction(
                declarations.RecordFunctionParameters,
                OperationKind.LocalFunction
            );
            startContext.RegisterOperationAction(
                callbacks.RecordMethodReference,
                OperationKind.MethodReference
            );
            startContext.RegisterCompilationEndAction(reporter.ReportDiagnostics);
        });
    }
}
