using System.Collections.Immutable;
using EffectSystem.Analyzers.Facts;
using EffectSystem.Analyzers.Facts.DeadlineFlow;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace EffectSystem.Analyzers.Diagnostics.DeadlineFlow;

/// <summary>Deadline から別の timeout を作らず、受け取った Deadline をそのまま下流へ渡しているかの検査</summary>
/// <remarks>Deadline の Remaining と At から導いた遅延の timeout 生成の EFFSYS014 と、下流へ渡す Deadline の置換の EFFSYS015 の報告</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DeadlineFlowAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Deadline から導いた遅延での timeout 生成を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor TimeoutRule = new(
        id: "EFFSYS014",
        title: "Deadline から別の timeout を作っている",
        messageFormat: "Deadline の Remaining と At から導いた遅延で timeout を作らない。受け取った Deadline と token を下流へ渡す。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "判定は同じ compilation の source で追跡できる値の流れ、helper、field、既知の delegate と、署名付き framework の timeout 生成面に限る。" +
            "外部 assembly と、interface、virtual、abstract、delegate 引数の呼出し先は追跡できず、そこで作られる timeout は検査できない。" +
            "Run を呼ばない境界の例外は、Deadline を自分で作る外側の入口が EffectRuntime.Run へ到達しないと証明できた場合だけに与え、証明できなければ与えない。" +
            "この診断が出ないことは、全体の適合の証明ではない.",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    /// <summary>受け取った Deadline の置換を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor ForwardingRule = new(
        id: "EFFSYS015",
        title: "受け取った Deadline を別の期限へ置き換えている",
        messageFormat: "下流へ渡す Deadline は受け取った Deadline そのものにする。構築、default、with、別の値、相対時間からの再構築で置き換えない。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "判定は同じ compilation の source で追跡できる引数、helper、既知の delegate に限り、外部 assembly と動的な呼出し先へ渡る置換は検査できない。" +
            "この診断が出ないことは、全体の適合の証明ではない.",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    /// <summary>このアナライザーが報告する EFFSYS014 と EFFSYS015 の診断情報の取得</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [TimeoutRule, ForwardingRule];

    /// <summary>呼出し単位の記録と、compilation 終了時の報告の登録</summary>
    /// <param name="context">解析処理を登録するコンテキスト</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(
            GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.RegisterCompilationStartAction(startContext =>
        {
            if (AnalyzerScope.IsTestProject(startContext.Compilation) ||
                DeadlineSymbols.Create(startContext.Compilation) is not { } symbols)
            {
                return;
            }

            var model = new DeadlineFlowModel(symbols);
            startContext.RegisterOperationBlockAction(model.Record);
            startContext.RegisterOperationAction(
                model.RecordInitializer,
                OperationKind.FieldInitializer,
                OperationKind.PropertyInitializer);
            startContext.RegisterCompilationEndAction(
                endContext => new DeadlineFlowReporter(model, TimeoutRule, ForwardingRule, endContext).ReportAll());
        });
    }
}
