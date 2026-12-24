using System.Collections.Immutable;
using EffectSystem.Analyzers.Facts;
using EffectSystem.Analyzers.Facts.DeadlineFlow;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace EffectSystem.Analyzers.Diagnostics.DeadlineFlow;

/// <summary>Deadline の伝播における通知元と期限の同一性の検査</summary>
/// <remarks>
/// Deadline 由来の追加 timeout を検出する EFFSYS014
/// 下流へ渡す Deadline の置換を検出する EFFSYS015
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DeadlineFlowAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Deadline から導いた遅延での timeout 生成を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor TimeoutRule = new(
        id: "EFFSYS014",
        title: "Deadline から別の timeout を作っている",
        messageFormat: "Deadline の Remaining と Budget から導いた遅延で timeout を作らない。受け取った Deadline と token を下流へ渡す。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "判定は同じ compilation の source で追跡できる値の流れ、helper の引数と戻り値と member への書込み、field、既知の delegate と、署名付き framework の timeout 生成面に限る。"
            + "helper が呼ぶ delegate 引数は再代入を反映した呼出し先に実引数を束縛し、既知の callback が捨てた入力の由来を結果へ伝播させず、timeout と member への書込みと戻り値へ追う。"
            + "member や primary constructor の引数や record の positional property に保存された delegate は、呼出し元が渡した実引数を辿り、source の factory や getter が返す delegate は、factory の引数を呼出し元の値へ束縛して辿る。"
            + "source の演算子と変換は Roslyn が選んだ method の呼出しとして被演算子を引数へ束縛して追い、他の assembly の演算子と変換は結果を未知として扱う。"
            + "外部 assembly と、interface、virtual、abstract の呼出し先、dynamic、source で解決できない delegate は追跡できず、そこで作られる timeout は検査できない。"
            + "Run を呼ばない境界の例外は、Deadline を自分で作った外側の入口が、その Deadline から timeout を作り、EffectRuntime.Run へ到達しないと証明できた場合だけに与える。"
            + "証明は、source の呼出し、using と foreach と await が暗黙に起動するコード、補間文字列と文字列連結の ToString、dynamic、framework の明示的な一覧にある member に限り、一覧にない framework の呼出しは Run へ届かないとは扱わない。"
            + "await の継続登録と foreach の要素変換と解放と using の解放は compiler の選択に従い、interface の暗黙の呼出しは実装と実行時の受信側の型を確定できる場合だけ証明する。利用側の async method builder と暗黙の await の extension GetAwaiter は証明しない。"
            + "framework の collection や comparer が呼ぶ Equals と GetHashCode と ToString は追わない。本体を持たない constructor と、呼出し元が渡した delegate 実引数でしか決まらない delegate は証明できないものとして扱う。"
            + "この診断が出ないことは、全体の適合の証明ではない.",
        customTags: WellKnownDiagnosticTags.CompilationEnd
    );

    /// <summary>受け取った Deadline の置換を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor ForwardingRule = new(
        id: "EFFSYS015",
        title: "受け取った Deadline を別の期限へ置き換えている",
        messageFormat: "下流へ渡す Deadline は受け取った Deadline そのものにする。構築、default、with、別の値、相対時間からの再構築で置き換えない。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "判定は同じ compilation の source で追跡できる引数、helper、既知の delegate に限り、外部 assembly と動的な呼出し先へ渡る置換は検査できない。"
            + "helper が呼ぶ delegate 引数が返す Deadline も、再代入を反映した既知の呼出し先へ実引数を束縛して追い、同じ入力か捕捉した値を返す場合は同一性を保つ。"
            + "source の演算子と変換は Roslyn が選んだ method の呼出しとして追い、他の assembly の演算子と変換は未知の Deadline を返すものとして扱う。"
            + "nullable な Deadline の欠如と、無関係な型引数の値と、source で呼出し先を解決できない delegate の結果と、未知の task の待機結果は、受け取った Deadline そのものとは扱わない。"
            + "受け取った Deadline は、引数の再代入と helper の戻り値を含む到達する定義が全て、呼出し時の値そのままの場合だけ保たれたとする。"
            + "この診断が出ないことは、全体の適合の証明ではない.",
        customTags: WellKnownDiagnosticTags.CompilationEnd
    );

    /// <summary>このアナライザーが報告する EFFSYS014 と EFFSYS015 の診断情報の取得</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [TimeoutRule, ForwardingRule];

    /// <summary>compilation 全体の流れを解析する callback の登録</summary>
    /// <param name="context">解析処理を登録するコンテキスト</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(
            GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics
        );
        context.RegisterCompilationStartAction(startContext =>
        {
            if (
                AnalyzerScope.IsTestProject(startContext.Compilation)
                || DeadlineSymbols.Create(startContext.Compilation) is not { } symbols
            )
            {
                return;
            }

            var model = new DeadlineFlowModel(symbols);
            startContext.RegisterOperationBlockAction(model.Record);
            startContext.RegisterOperationAction(
                model.RecordOperation,
                OperationKind.FieldInitializer,
                OperationKind.PropertyInitializer,
                OperationKind.SimpleAssignment,
                OperationKind.CoalesceAssignment
            );
            startContext.RegisterCompilationEndAction(endContext =>
                new DeadlineFlowReporter(model, TimeoutRule, ForwardingRule, endContext).ReportAll()
            );
        });
    }
}
