using System.Linq;
using EffectSystem.Analyzers.Facts.LocalValueFlow;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>参照の位置へ到達するローカル変数か引数の定義の取得</summary>
internal static class ReachingDefinitions
{
    /// <summary>参照を自分の値に含む代入を除いた参照の位置へ到達する定義</summary>
    /// <param name="variable">参照されるローカル変数か引数</param>
    /// <param name="root">変数を含む本体の起点</param>
    /// <param name="position">参照の構文位置</param>
    /// <returns>参照が属する代入の直前に到達する定義へ置き換えた定義</returns>
    internal static ReachingValues BeforeOwnAssignment(
        ISymbol variable,
        IOperation root,
        int position
    )
    {
        var reaching = LocalValueFlowFacts.ReachingSymbolValues(variable, root, position);
        var own = reaching.Values.Where(value => value.Syntax.Span.Contains(position)).ToList();
        if (own.Count == 0)
            return reaching;

        var before = own.Select(value =>
                LocalValueFlowFacts.ReachingSymbolValues(variable, root, AssignmentStart(value))
            )
            .ToList();
        return new ReachingValues(
            reaching.Values.Except(own).Concat(before.SelectMany(values => values.Values)).ToList(),
            reaching.IncomingReaches || before.Any(values => values.IncomingReaches)
        );
    }

    /// <summary>定義値を持つ代入か宣言の構文位置</summary>
    /// <param name="value">定義の値の operation</param>
    /// <returns>見つからなければ値自身の開始位置となる値を含む代入か宣言の開始位置</returns>
    private static int AssignmentStart(IOperation value)
    {
        for (var current = value.Parent; current is not null; current = current.Parent)
        {
            if (
                current
                is ISimpleAssignmentOperation
                    or ICoalesceAssignmentOperation
                    or IVariableDeclaratorOperation
            )
                return current.Syntax.SpanStart;
        }

        return value.Syntax.SpanStart;
    }
}
