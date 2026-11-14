using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>到達値フロー状態の合流規則</summary>
internal static class FlowStateMerger
{
    /// <summary>二つの到達状態の合流</summary>
    /// <param name="first">先行する到達状態</param>
    /// <param name="second">後続する到達状態</param>
    /// <returns>重複値を除いた到達状態</returns>
    internal static FlowState Merge(FlowState first, FlowState second)
    {
        if (!first.CanContinue)
            return second;
        if (!second.CanContinue)
            return first;

        var result = new List<IOperation>(first.Values);
        foreach (var candidate in second.Values)
        {
            var duplicate = false;
            foreach (var existingSyntax in result.Select(existing => existing.Syntax))
            {
                if (
                    existingSyntax.SyntaxTree == candidate.Syntax.SyntaxTree
                    && existingSyntax.Span == candidate.Syntax.Span
                )
                {
                    duplicate = true;
                    break;
                }
            }

            if (!duplicate)
                result.Add(candidate);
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
    /// <returns>どちらかの経路で null かもしれない開始時の値が届けば未確認で、届く経路が全て null でないと確かめた後なら確認済みで、届かなければ届かない状態</returns>
    internal static IncomingState Join(IncomingState first, IncomingState second) =>
        first > second ? first : second;
}
