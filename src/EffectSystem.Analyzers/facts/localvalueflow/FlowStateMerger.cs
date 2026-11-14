using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>到達値フロー状態の合流規則</summary>
internal static class FlowStateMerger
{
    /// <summary>二つの到達状態の合流</summary>
    /// <param name="first">先行する到達状態</param>
    /// <param name="second">後続する到達状態</param>
    /// <returns>重複する定義値を除いた到達状態で、両方の経路で確認済みの定義値だけが確認済みの状態</returns>
    internal static FlowState Merge(FlowState first, FlowState second)
    {
        if (!first.CanContinue)
            return second;
        if (!second.CanContinue)
            return first;

        var result = new List<ReachingDefinition>(first.Values);
        foreach (var candidate in second.Values)
        {
            var index = IndexOf(result, candidate.Value);
            if (index < 0)
                result.Add(candidate);
            else if (result[index].Present && !candidate.Present)
                result[index] = result[index] with { Present = false };
        }

        return new FlowState(
            result,
            canContinue: true,
            incoming: Join(first.Incoming, second.Incoming)
        );
    }

    /// <summary>二つの経路の本体開始時の値の状態の合流</summary>
    /// <param name="first">先行する経路の状態</param>
    /// <param name="second">後続する経路の状態</param>
    /// <returns>同じ状態ならその状態で、どちらかが届かなければ他方の状態で、届く状態が異なれば null かもしれない未確認の状態</returns>
    internal static IncomingState Join(IncomingState first, IncomingState second)
    {
        if (first == second || second == IncomingState.None)
            return first;

        return first == IncomingState.None ? second : IncomingState.Unfiltered;
    }

    /// <summary>先行する状態へ合流した結果が先行する状態から広がらなかったかの判定</summary>
    /// <param name="previous">合流で先行した状態</param>
    /// <param name="merged">previous を先行して合流した状態</param>
    /// <returns>定義値が増えず、開始時の値の状態と各定義値の確認済みの区別が変わらなければ true</returns>
    /// <remarks>合流は先行する状態の定義値を順序のまま残すので、同じ位置の定義値を比べる規則</remarks>
    internal static bool IsUnchanged(FlowState previous, FlowState merged)
    {
        if (merged.Values.Count != previous.Values.Count || merged.Incoming != previous.Incoming)
            return false;

        for (var index = 0; index < previous.Values.Count; index++)
        {
            if (merged.Values[index].Present != previous.Values[index].Present)
                return false;
        }

        return true;
    }

    /// <summary>同じ source の位置の定義値の検索</summary>
    /// <param name="definitions">検索する定義値</param>
    /// <param name="value">探す定義値</param>
    /// <returns>同じ構文木の同じ範囲を持つ定義値の位置で、無ければ負の値</returns>
    private static int IndexOf(List<ReachingDefinition> definitions, IOperation value)
    {
        var syntax = value.Syntax;
        for (var index = 0; index < definitions.Count; index++)
        {
            var existing = definitions[index].Value.Syntax;
            if (existing.SyntaxTree == syntax.SyntaxTree && existing.Span == syntax.Span)
                return index;
        }

        return -1;
    }
}
