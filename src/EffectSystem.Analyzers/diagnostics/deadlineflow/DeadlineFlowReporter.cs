using System.Linq;
using EffectSystem.Analyzers.Facts;
using EffectSystem.Analyzers.Facts.DeadlineFlow;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics.DeadlineFlow;

/// <summary>固定点に達した Deadline 由来の遅延の流れに基づく診断の報告</summary>
/// <param name="model">記録した呼出し単位と要約を保持する model</param>
/// <param name="timeoutRule">Deadline から導いた timeout の診断規則</param>
/// <param name="forwardingRule">Deadline の置換の診断規則</param>
/// <param name="context">compilation 終了時の解析文脈</param>
internal sealed class DeadlineFlowReporter(
    DeadlineFlowModel model,
    DiagnosticDescriptor timeoutRule,
    DiagnosticDescriptor forwardingRule,
    CompilationAnalysisContext context
) : IDeadlineFindings
{
    /// <summary>入口が Run へ到達しない証明</summary>
    private readonly RunReachability _reachability = new(model);

    /// <summary>全ての入口の単位を固定点の要約で走査した診断の報告</summary>
    internal void ReportAll()
    {
        model.Prepare();
        model.Compute();
        foreach (var unit in model.TopLevelUnits.ToArray())
            new DeadlineUnitWalker(model, unit, this).Walk();
    }

    /// <summary>Deadline から導いた遅延で timeout を作る呼出しの診断</summary>
    /// <param name="unit">呼出しを含む最上位の単位</param>
    /// <param name="operation">timeout の生成か生成先の helper への遅延の受け渡しを行う呼出し</param>
    /// <param name="origin">timeout へ渡る遅延の由来</param>
    public void TimeoutSink(DeadlineUnit unit, IOperation operation, FlowValue origin)
    {
        if (IsOwnedNotification(unit, operation) || IsBoundary(unit, operation, origin))
            return;

        context.ReportDiagnostic(Diagnostic.Create(timeoutRule, operation.Syntax.GetLocation()));
    }

    /// <summary>受け取った Deadline を別の Deadline に置き換える箇所の診断</summary>
    /// <param name="unit">箇所を含む最上位の単位</param>
    /// <param name="operation">Deadline の置換が生じる引数式か相対時間から再構築する helper の呼出し</param>
    public void Replacement(DeadlineUnit unit, IOperation operation) =>
        context.ReportDiagnostic(Diagnostic.Create(forwardingRule, operation.Syntax.GetLocation()));

    /// <summary>EffectSystem の通知 owner が固定された署名で呼ぶ timer 操作かの判定</summary>
    /// <param name="unit">呼出しを含む最上位の単位</param>
    /// <param name="operation">判定する呼出し</param>
    /// <returns>EFFSYS001 と共有する owner の分類に一致する場合に true</returns>
    private static bool IsOwnedNotification(DeadlineUnit unit, IOperation operation) =>
        operation is IInvocationOperation invocation
        && DeadlineNotificationOwnerFacts.IsOwnedInvocation(unit.Symbol, invocation);

    /// <summary>Run を呼ばない外側の入口が自分で作った Deadline から作る timeout の判定</summary>
    /// <param name="unit">呼出しを含む最上位の単位</param>
    /// <param name="operation">判定する呼出し</param>
    /// <param name="origin">timeout へ渡る遅延の由来</param>
    /// <returns>遅延の導出元が全て入口の範囲で作られた Deadline であり Run への到達が無いと証明できる外側の入口なら true</returns>
    private bool IsBoundary(DeadlineUnit unit, IOperation operation, FlowValue origin) =>
        origin.Created
        && !origin.Foreign
        && unit.Symbol is IMethodSymbol method
        && AnalyzerScope.IsOuterEntry(AnalyzerScope.NamespaceOf(method))
        && !DeadlineOperationFacts.HasIncomingDeadline(operation, unit, model.Symbols)
        && _reachability.IsRunFree(unit);
}
