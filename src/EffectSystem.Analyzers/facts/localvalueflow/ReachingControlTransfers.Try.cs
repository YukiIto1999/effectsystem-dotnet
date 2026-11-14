using System.Collections.Generic;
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
        var region = new TryRegion(operation, enclosing);
        _region = region;
        var result = analysis.AnalyzeOperation(operation.Body, incoming);
        var bodyThrown = region.Thrown;
        region.Thrown = new FlowState([], false);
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
        var thrown = FlowStateMerger.Merge(bodyThrown, region.Thrown);
        if (region.Departures is { } departures)
        {
            foreach (var departure in departures)
                Depart(departure.Operation, Finalize(analysis, operation.Finally, departure.State));
        }
        Throw(Finalize(analysis, operation.Finally, thrown));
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
        var region = new Region(scope, _region);
        _region = region;
        return region;
    }

    /// <summary>解放の領域の終了と領域を出た経路の解放の例外</summary>
    /// <param name="region">現在の領域として登録した領域</param>
    private void Leave(Region region)
    {
        _region = region.Enclosing;
        if (region.Departures is not { } departures)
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

    /// <summary>この所有者だけが更新する領域を出る制御移譲の作業状態</summary>
    /// <param name="scope">この領域を所有する構文の範囲</param>
    /// <param name="enclosing">この領域を囲む領域</param>
    private class Region(TextSpan scope, Region? enclosing)
    {
        /// <summary>この領域を所有する構文の範囲</summary>
        /// <value>領域の外へ出る分岐先の判定に使う source の範囲</value>
        internal TextSpan Scope { get; } = scope;

        /// <summary>この領域を囲む最も内側の領域</summary>
        /// <value>囲む領域か最も外側を示す null</value>
        internal Region? Enclosing { get; } = enclosing;

        /// <summary>領域を出た後の finally か解放の評価の後に再開する分岐と return</summary>
        /// <value>移譲がなければ null となる所有者の外へ渡さない移譲の記録</value>
        internal List<Departure>? Departures { get; private set; }

        /// <summary>領域を出る分岐か return の記録</summary>
        /// <param name="departure">移譲する分岐か return</param>
        internal void AddDeparture(Departure departure) => (Departures ??= []).Add(departure);
    }

    /// <summary>catch が受ける例外の状態を持つ try 領域</summary>
    /// <param name="operation">この領域を所有する try</param>
    /// <param name="enclosing">この領域を囲む領域</param>
    private sealed class TryRegion(ITryOperation operation, Region? enclosing)
        : Region(operation.Syntax.Span, enclosing)
    {
        /// <summary>現在の本体か handler から例外へ移る状態</summary>
        /// <value>所有者が合流と本体から handler への切替えを行う例外の状態</value>
        internal FlowState Thrown { get; set; } = new([], false);
    }

    /// <summary>try か解放の領域を出る分岐か return の記録</summary>
    /// <param name="Operation">移譲する分岐か return</param>
    /// <param name="State">移譲する直前の状態</param>
    private readonly record struct Departure(IOperation Operation, FlowState State);
}
