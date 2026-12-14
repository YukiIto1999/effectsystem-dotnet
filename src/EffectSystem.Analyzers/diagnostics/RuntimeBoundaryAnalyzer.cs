using System;
using System.Collections.Immutable;
using EffectSystem.Analyzers.Facts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics;

/// <summary><c>Effect</c> が許可された実行箇所以外で実行されていないかの検査</summary>
/// <remarks>Domain、Application、Infrastructure の各名前空間から <c>EffectRuntime.Run</c> または内部の <c>Effect.Run</c> を直接呼び出した場合の EFFSYS002 の報告</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RuntimeBoundaryAnalyzer : DiagnosticAnalyzer
{
    /// <summary>公開 runtime 型を識別する metadata 名接頭辞</summary>
    private const string EffectRuntimeMetadataPrefix = "EffectSystem.Domain.EffectRuntime";

    /// <summary>境界外の効果実行を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "EFFSYS002",
        title: "効果を境界の外で実行している",
        messageFormat: "EffectRuntime.Run と Effect.Run は composition の境界に限る。domain と application と infrastructure では実行しない。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>このアナライザーが報告する EFFSYS002 の診断情報の取得</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Rule);

    /// <summary>メソッド呼び出しに対する解析処理の登録</summary>
    /// <param name="context">解析処理を登録するコンテキスト</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    /// <summary>効果実行メソッドの境界判定</summary>
    /// <param name="context">呼出し operation の解析文脈</param>
    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (
            method.Name != "Run"
            || (
                !method
                    .ContainingType.OriginalDefinition.ToDisplayString()
                    .StartsWith(EffectRuntimeMetadataPrefix, StringComparison.Ordinal)
                && !EffectTypeFacts.IsDirectEffectRun(method)
            )
        )
        {
            return;
        }

        if (
            AnalyzerScope.IsLibsLayer(AnalyzerScope.NamespaceOf(context))
            && !AnalyzerScope.IsEffectSystemDefinitionSymbol(context.ContainingSymbol)
        )
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation()));
        }
    }
}
