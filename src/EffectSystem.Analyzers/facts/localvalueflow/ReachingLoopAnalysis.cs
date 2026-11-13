using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>loop の条件と戻り辺と明示的な分岐先の到達解析</summary>
internal static class ReachingLoopAnalysis
{
    /// <summary>loop の種類に応じた反復と終了の解析</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="loop">解析する loop</param>
    /// <param name="incoming">最初の反復より前の状態</param>
    /// <returns>条件か break を経て loop の後へ届く状態</returns>
    internal static FlowState Analyze(
        ReachingLocalValueAnalysis analysis,
        ILoopOperation loop,
        FlowState incoming
    ) =>
        loop switch
        {
            IForLoopOperation counted => AnalyzeFor(analysis, counted, incoming),
            IWhileLoopOperation conditional => AnalyzeWhile(analysis, conditional, incoming),
            _ => AnalyzeEnumeration(analysis, loop, incoming),
        };

    /// <summary>for の初期化と条件と反復末尾の解析</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="loop">解析する for</param>
    /// <param name="incoming">初期化より前の状態</param>
    /// <returns>条件か break を経た終了状態</returns>
    private static FlowState AnalyzeFor(
        ReachingLocalValueAnalysis analysis,
        IForLoopOperation loop,
        FlowState incoming
    )
    {
        var initial = analysis.AnalyzeSequence(loop.Before, incoming);
        var head = analysis.Transfers.AtHead(loop, initial);
        var tested = loop.Condition is { } condition
            ? analysis.AnalyzeOperation(condition, head)
            : head;
        var entered = CanChoose(loop.Condition, true) ? tested : new FlowState([], false);
        var afterBody = analysis.AnalyzeOperation(loop.Body, entered);
        var bottom = analysis.Transfers.At(loop.ContinueLabel, afterBody);
        analysis.Transfers.Repeat(loop, analysis.AnalyzeSequence(loop.AtLoopBottom, bottom));
        var exited = CanChoose(loop.Condition, false) ? tested : new FlowState([], false);
        return analysis.Transfers.At(loop.ExitLabel, exited);
    }

    /// <summary>while と do の条件評価順序の解析</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="loop">解析する条件付き loop</param>
    /// <param name="incoming">最初の反復より前の状態</param>
    /// <returns>条件か break を経た終了状態</returns>
    private static FlowState AnalyzeWhile(
        ReachingLocalValueAnalysis analysis,
        IWhileLoopOperation loop,
        FlowState incoming
    )
    {
        var head = analysis.Transfers.AtHead(loop, incoming);
        var tested = head;
        if (loop.ConditionIsTop && loop.Condition is { } topCondition)
            tested = analysis.AnalyzeOperation(topCondition, head);
        var entered =
            !loop.ConditionIsTop || CanChoose(loop.Condition, true)
                ? tested
                : new FlowState([], false);
        var afterBody = analysis.AnalyzeOperation(loop.Body, entered);
        var continued = analysis.Transfers.At(loop.ContinueLabel, afterBody);
        var bottom = continued;
        if (!loop.ConditionIsTop && loop.Condition is { } bottomCondition)
            bottom = analysis.AnalyzeOperation(bottomCondition, continued);
        if (loop.ConditionIsTop || CanChoose(loop.Condition, true))
            analysis.Transfers.Repeat(loop, bottom);
        var testedExit = loop.ConditionIsTop ? tested : bottom;
        var exited = CanChoose(loop.Condition, false) ? testedExit : new FlowState([], false);
        return analysis.Transfers.At(loop.ExitLabel, exited);
    }

    /// <summary>零回以上の列挙の反復と明示的な終了と各反復の列挙の失敗と出口の解放が失敗する例外経路の解析</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="loop">解析する列挙 loop</param>
    /// <param name="incoming">列挙対象の評価より前の状態</param>
    /// <returns>列挙の完了か break を経た終了状態</returns>
    /// <remarks>
    /// 解放が実行され得る列挙の例外経路は完了と break と本体から出る return と goto
    /// 完了と break の終了状態が含む反復の先頭の状態が表す各反復の列挙の失敗
    /// 解放を持たない列挙の例外経路は反復の先頭の状態だけ
    /// </remarks>
    private static FlowState AnalyzeEnumeration(
        ReachingLocalValueAnalysis analysis,
        ILoopOperation loop,
        FlowState incoming
    )
    {
        var each = loop as IForEachLoopOperation;
        var initial = each is null
            ? incoming
            : analysis.AnalyzeOperation(each.Collection, incoming);
        var head = analysis.Transfers.AtHead(loop, initial);
        var disposing = each is not null && EnumeratorDisposalFacts.MayDispose(each);
        if (each is not null && !disposing)
            analysis.Transfers.Throw(head);
        var afterBody = disposing
            ? analysis.Transfers.AnalyzeDisposing(analysis, loop.Syntax.Span, loop.Body, head)
            : analysis.AnalyzeOperation(loop.Body, head);
        var bottom = analysis.Transfers.At(loop.ContinueLabel, afterBody);
        analysis.Transfers.Repeat(loop, bottom);
        var exited = analysis.Transfers.At(loop.ExitLabel, FlowStateMerger.Merge(head, bottom));
        if (disposing)
            analysis.Transfers.Throw(exited);
        return exited;
    }

    /// <summary>定数の条件が許す分岐の判定</summary>
    /// <param name="condition">評価する条件か無条件の反復を示す null</param>
    /// <param name="value">調べる条件の結果</param>
    /// <returns>条件の結果が成立し得る場合に true</returns>
    internal static bool CanChoose(IOperation? condition, bool value) =>
        condition is null
            ? value
            : condition.ConstantValue is not { HasValue: true, Value: bool constant }
                || constant == value;
}
