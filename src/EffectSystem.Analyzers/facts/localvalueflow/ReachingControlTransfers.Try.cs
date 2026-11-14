using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>try の例外経路と finally と暗黙の解放を通る制御移譲を持つ到達状態の合流</summary>
internal sealed partial class ReachingControlTransfers
{
    /// <summary>解析中の最も内側の try か解放の領域</summary>
    private Region? _region;

    /// <summary>catch の入力と全終了経路の finally の解析</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="operation">解析する try</param>
    /// <param name="incoming">try の直前の状態</param>
    /// <returns>finally を通過して次の文へ進む状態</returns>
    internal FlowState AnalyzeTry(
        ReachingLocalValueAnalysis analysis,
        ITryOperation operation,
        FlowState incoming
    )
    {
        var enclosing = _region;
        var region = new Region(operation.Syntax.Span, enclosing, RegionKind.Try);
        _region = region;
        var result = analysis.AnalyzeOperation(operation.Body, incoming);
        var bodyThrown = region.TakeThrown();
        var catchInput = FlowStateMerger.Merge(incoming, bodyThrown);
        foreach (var handler in operation.Catches)
        {
            var filtered = handler.Filter is { } filter
                ? analysis.AnalyzeOperation(filter, catchInput)
                : catchInput;
            result = FlowStateMerger.Merge(
                result,
                analysis.AnalyzeOperation(handler.Handler, filtered)
            );
        }
        _region = enclosing;
        var escaped = FlowStateMerger.Merge(bodyThrown, region.TakeThrown());
        if (region.TakeDepartures() is { } departures)
        {
            foreach (var departure in departures)
                Depart(departure.Operation, Finalize(analysis, operation.Finally, departure.State));
        }
        Throw(Finalize(analysis, operation.Finally, escaped));
        return Finalize(analysis, operation.Finally, result);
    }

    /// <summary>単一の本体の解析と本体から領域を出る経路の暗黙の解放</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="scope">解放の対象を所有する構文の範囲</param>
    /// <param name="body">領域の中で評価する本体</param>
    /// <param name="incoming">本体の直前の状態</param>
    /// <returns>本体の末尾へ進む状態</returns>
    /// <remarks>
    /// 本体の中の finally を通過した後の状態で解放が例外を発生させる順序
    /// 本体の中の catch へ届かず領域を囲む try へ渡す解放の例外
    /// 解放を通る経路は範囲の外の分岐先へ向かう分岐と return
    /// 本体の末尾への到達の解放は呼び出し側が担う経路
    /// </remarks>
    internal FlowState AnalyzeDisposing(
        ReachingLocalValueAnalysis analysis,
        TextSpan scope,
        IOperation body,
        FlowState incoming
    )
    {
        var region = Enter(scope);
        var result = analysis.AnalyzeOperation(body, incoming);
        Leave(region);
        return result;
    }

    /// <summary>operation 列の途中からの解析と列の残りから領域を出る経路の暗黙の解放</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="scope">解放の対象を所有する構文の範囲</param>
    /// <param name="operations">領域の中で評価する operation 列の全体</param>
    /// <param name="start">領域の最初の operation の列の位置</param>
    /// <param name="incoming">領域の直前の状態</param>
    /// <returns>列の末尾へ進む状態</returns>
    /// <remarks>列の残りを複製せず位置だけで範囲を示す解析</remarks>
    internal FlowState AnalyzeDisposing(
        ReachingLocalValueAnalysis analysis,
        TextSpan scope,
        ImmutableArray<IOperation> operations,
        int start,
        FlowState incoming
    )
    {
        var region = Enter(scope);
        var result = analysis.AnalyzeSequence(operations, start, incoming);
        Leave(region);
        return result;
    }

    /// <summary>解放の領域の開始</summary>
    /// <param name="scope">解放の対象を所有する構文の範囲</param>
    /// <returns>現在の領域として登録した領域</returns>
    private Region Enter(TextSpan scope)
    {
        var region = new Region(scope, _region, RegionKind.Cleanup);
        _region = region;
        return region;
    }

    /// <summary>解放の領域の終了と領域を出た経路の解放の例外</summary>
    /// <param name="region">現在の領域として登録した領域</param>
    private void Leave(Region region)
    {
        _region = region.Enclosing;
        if (region.TakeDepartures() is not { } departures)
            return;
        foreach (var departure in departures)
        {
            Throw(departure.State);
            Depart(departure.Operation, departure.State);
        }
    }

    /// <summary>分岐が現在の領域を出るかの判定</summary>
    /// <param name="region">現在の try か解放の領域</param>
    /// <param name="operation">分岐か return</param>
    /// <returns>return か領域の外への分岐なら true</returns>
    private bool Exits(Region region, IOperation operation) =>
        operation is not IBranchOperation branch
        || _owners is null
        || !_owners.TryGetValue(branch.Target, out var owner)
        || !region.Scope.Contains(owner.Syntax.Span);

    /// <summary>到達した経路に対する finally の実行</summary>
    /// <param name="analysis">source の再帰解析</param>
    /// <param name="block">finally の本体か不在を示す null</param>
    /// <param name="state">finally へ入る経路の状態</param>
    /// <returns>finally の評価後の状態</returns>
    private static FlowState Finalize(
        ReachingLocalValueAnalysis analysis,
        IBlockOperation? block,
        FlowState state
    ) => block is not null && state.CanContinue ? analysis.AnalyzeOperation(block, state) : state;
}
