using System.Collections.Immutable;
using EffectSystem.Analyzers.Facts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics;

/// <summary>Effect 型消去の早期警告</summary>
/// <remarks>純粋核で Effect と runtime-erased 型の間に生じる conversion を報告する。</remarks>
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
        isEnabledByDefault: true);

    /// <summary>Effect 型消去診断の記述子集合</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Rule);

    /// <summary>Effect 型消去解析の登録</summary>
    /// <param name="context">解析 action の登録先</param>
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
        if (!conversion.Conversion.Exists ||
            (conversion.IsImplicit && !conversion.Conversion.IsImplicit) ||
            !AnalyzerScope.IsPureCore(AnalyzerScope.NamespaceOf(context)))
        {
            return;
        }

        if (EffectTypeFacts.ErasesOrRecoversEffectType(conversion.Operand.Type, conversion.Type))
            context.ReportDiagnostic(Diagnostic.Create(Rule, conversion.Syntax.GetLocation()));
    }
}
