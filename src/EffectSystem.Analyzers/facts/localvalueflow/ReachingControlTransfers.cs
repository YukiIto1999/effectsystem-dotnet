using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>分岐先と loop の戻り辺へ届く定義の有限な合流</summary>
internal sealed class ReachingControlTransfers
{
    /// <summary>分岐先ごとの到達状態</summary>
    private Dictionary<ILabelSymbol, FlowState>? _labels;

    /// <summary>loop の次の反復へ届く状態</summary>
    private Dictionary<ILoopOperation, FlowState>? _backedges;

    /// <summary>分岐先を所有する source の operation</summary>
    private Dictionary<ILabelSymbol, IOperation>? _owners;

    /// <summary>try を持つ本体だけに作成する領域の stack</summary>
    private Stack<ReachingTryScope>? _scopes;

    /// <summary>通過する finally を持ち得る現在の try 領域</summary>
    /// <value>内側の try を先頭とする解析中の領域</value>
    internal Stack<ReachingTryScope> Scopes => _scopes ??= new();

    /// <summary>最後の走査で分岐先の定義が増えた状態</summary>
    /// <value>分岐先か戻り辺の状態に増分があれば true</value>
    internal bool Changed { get; set; }

    /// <summary>正常な return へ届く状態</summary>
    /// <value>finally の通過後の正常終了の合流</value>
    internal FlowState Returns { get; private set; } = new([], false);

    /// <summary>分岐先の所有者の登録</summary>
    /// <param name="operation">所有するラベルを登録する operation</param>
    internal void Index(IOperation operation)
    {
        switch (operation)
        {
            case ILabeledOperation label:
                Register(label.Label, label);
                break;
            case ILoopOperation loop:
                Register(loop.ExitLabel, loop);
                Register(loop.ContinueLabel, loop);
                break;
            case ISwitchOperation selection:
                Register(selection.ExitLabel, selection);
                break;
            case ICaseClauseOperation { Label: { } caseLabel } clause:
                Register(caseLabel, clause);
                break;
        }
    }

    /// <summary>ラベルへの分岐と通常経路の合流</summary>
    /// <param name="label">到着するラベル</param>
    /// <param name="incoming">通常経路からの状態</param>
    /// <returns>両方の経路が持つ定義の合流</returns>
    internal FlowState At(ILabelSymbol label, FlowState incoming) =>
        _labels is not null && _labels.TryGetValue(label, out var branched)
            ? FlowStateMerger.Merge(incoming, branched)
            : incoming;

    /// <summary>loop の最初の入力と戻り辺の合流</summary>
    /// <param name="loop">反復する loop</param>
    /// <param name="incoming">最初の反復の前の状態</param>
    /// <returns>全反復の先頭へ届く定義</returns>
    internal FlowState AtHead(ILoopOperation loop, FlowState incoming) =>
        _backedges is not null && _backedges.TryGetValue(loop, out var repeated)
            ? FlowStateMerger.Merge(incoming, repeated)
            : incoming;

    /// <summary>次の反復へ届く定義の追加</summary>
    /// <param name="loop">反復する loop</param>
    /// <param name="state">戻り辺へ届く状態</param>
    internal void Repeat(ILoopOperation loop, FlowState state)
    {
        if (state.CanContinue)
            Changed |= Add(_backedges ??= new(), loop, state);
    }

    /// <summary>finally の通過を含む分岐と正常終了の記録</summary>
    /// <param name="operation">break と continue と goto か return</param>
    /// <param name="state">制御を渡す直前の状態</param>
    internal void Depart(IOperation operation, FlowState state)
    {
        if (!state.CanContinue)
            return;
        if (_scopes is { Count: > 0 } && Exits(_scopes.Peek(), operation))
        {
            _scopes.Peek().Departures.Add((operation, state));
            return;
        }
        if (operation is IBranchOperation branch)
            Changed |= Add(_labels ??= new(SymbolEqualityComparer.Default), branch.Target, state);
        else
            Returns = FlowStateMerger.Merge(Returns, state);
    }

    /// <summary>現在の try の例外経路への状態の追加</summary>
    /// <param name="state">例外が発生する直前の状態</param>
    internal void Throw(FlowState state)
    {
        if (_scopes is { Count: > 0 })
            _scopes.Peek().Thrown = FlowStateMerger.Merge(_scopes.Peek().Thrown, state);
    }

    /// <summary>分岐先の source の所有者の保持</summary>
    /// <param name="label">分岐先のラベル</param>
    /// <param name="owner">ラベルを宣言する operation</param>
    private void Register(ILabelSymbol label, IOperation owner) =>
        (_owners ??= new(SymbolEqualityComparer.Default))[label] = owner;

    /// <summary>分岐が現在の try 領域を出るかの判定</summary>
    /// <param name="scope">現在の try 領域</param>
    /// <param name="operation">分岐か return</param>
    /// <returns>return か領域の外への分岐なら true</returns>
    private bool Exits(ReachingTryScope scope, IOperation operation) =>
        operation is not IBranchOperation branch
        || _owners is null
        || !_owners.TryGetValue(branch.Target, out var owner)
        || !scope.Operation.Syntax.Span.Contains(owner.Syntax.Span);

    /// <summary>既存の合流点へ増分だけを追加する処理</summary>
    /// <typeparam name="T">合流点の key の型</typeparam>
    /// <param name="states">合流点ごとの状態</param>
    /// <param name="key">更新する合流点</param>
    /// <param name="state">新しい経路の状態</param>
    /// <returns>到達可能性か初期値か定義集合が増えた場合に true</returns>
    private static bool Add<T>(Dictionary<T, FlowState> states, T key, FlowState state)
        where T : notnull
    {
        if (!state.CanContinue)
            return false;
        if (!states.TryGetValue(key, out var previous))
        {
            states.Add(key, state);
            return true;
        }
        var merged = FlowStateMerger.Merge(previous, state);
        if (
            merged.Values.Count == previous.Values.Count
            && merged.IncomingReaches == previous.IncomingReaches
        )
            return false;
        states[key] = merged;
        return true;
    }
}
