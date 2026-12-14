using System.Collections.Immutable;
using EffectSystem.Analyzers.Facts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics;

/// <summary><c>Effect</c> と別の実行時型との間の変換の検査</summary>
/// <remarks>Domain および Application のコードで、<c>Effect</c> を <c>object</c> などへ変換した場合、またはその型から <c>Effect</c> へ戻した場合の EFFSYS009 の報告</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EffectTypeErasureAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Effect 型消去を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "EFFSYS009",
        title: "Effect の型消去を早期警告している",
        messageFormat: "早期警告: Effect を別の実行時型へ型消去せず、実行時型から Effect へ復元しない。要求能力を型 R に保持する。",
        category: "Effect.EarlyWarning",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>このアナライザーが報告する EFFSYS009 の診断情報の取得</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Rule);

    /// <summary>型変換に対する解析処理の登録</summary>
    /// <param name="context">解析処理を登録するコンテキスト</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(AnalyzeConversion, OperationKind.Conversion);
    }

    /// <summary>Effect の runtime-erased 型変換検査</summary>
    /// <param name="context">conversion operation の解析文脈</param>
    private static void AnalyzeConversion(OperationAnalysisContext context)
    {
        var conversion = (IConversionOperation)context.Operation;
        if (
            !conversion.Conversion.Exists
            || (conversion.IsImplicit && !conversion.Conversion.IsImplicit)
            || !AnalyzerScope.IsPureCore(AnalyzerScope.NamespaceOf(context))
        )
        {
            return;
        }

        if (EffectTypeFacts.ErasesOrRecoversEffectType(conversion.Operand.Type, conversion.Type))
            context.ReportDiagnostic(Diagnostic.Create(Rule, conversion.Syntax.GetLocation()));
    }
}
