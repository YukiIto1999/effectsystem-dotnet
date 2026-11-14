using System.Collections.Generic;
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
    /// <param name="entries">引数の呼出し時の値の開始状態を呼出し側の文脈から決める問合せで、呼出し側を持たない単独の本体なら null</param>
    /// <returns>参照が属する代入の直前に到達する定義へ置き換えた定義と、各定義が null でないと確かめられたか</returns>
    internal static ReachingValues BeforeOwnAssignment(
        ISymbol variable,
        IOperation root,
        int position,
        IParameterEntries? entries = null
    )
    {
        var reaching = LocalValueFlowFacts.ReachingSymbolValues(variable, root, position, entries);
        var definitions = reaching.Values;
        if (!ContainsOwn(definitions, position))
            return reaching;

        var values = new List<ReachingDefinition>(definitions.Count);
        for (var index = 0; index < definitions.Count; index++)
        {
            if (!IsOwn(definitions[index], position))
                values.Add(definitions[index]);
        }

        var incoming = reaching.Incoming;
        for (var index = 0; index < definitions.Count; index++)
        {
            if (!IsOwn(definitions[index], position))
                continue;

            var before = LocalValueFlowFacts.ReachingSymbolValues(
                variable,
                root,
                AssignmentStart(definitions[index].Value),
                entries
            );
            values.AddRange(before.Values);
            incoming = FlowStateMerger.Join(incoming, before.Incoming);
        }

        return new ReachingValues(values, incoming);
    }

    /// <summary>合体代入の代入先の変数が評価前に null か null でないかの判定</summary>
    /// <param name="target">合体代入の代入先か <c>??</c> の左辺</param>
    /// <param name="entries">引数の呼出し時の値の開始状態を呼出し側の文脈から決める問合せで、呼出し側を持たない単独の本体なら null</param>
    /// <returns>ローカル変数か引数の参照で、全ての書込みを位置で追えて定義値から証明できる場合だけその状態で、他は決められない状態</returns>
    internal static NullState NullStateOf(IOperation target, IParameterEntries? entries = null)
    {
        var reference = ValueNullness.Unconverted(target);
        ISymbol? variable = reference switch
        {
            ILocalReferenceOperation local => local.Local,
            IParameterReferenceOperation parameter => parameter.Parameter,
            _ => null,
        };
        return variable is null
            ? NullState.Unknown
            : LocalValueFlowFacts.NullStateAt(
                variable,
                DeadlineOperationFacts.Topmost(reference),
                reference.Syntax.SpanStart,
                entries
            );
    }

    /// <summary>参照の位置を含む定義値が一つでもあるかの判定</summary>
    /// <param name="definitions">参照の位置へ到達する定義値</param>
    /// <param name="position">参照の構文位置</param>
    /// <returns>参照を自分の値に含む定義値があれば true</returns>
    private static bool ContainsOwn(List<ReachingDefinition> definitions, int position)
    {
        for (var index = 0; index < definitions.Count; index++)
        {
            if (IsOwn(definitions[index], position))
                return true;
        }

        return false;
    }

    /// <summary>定義値が参照の位置を自分の値に含む判定</summary>
    /// <param name="definition">参照の位置へ到達する定義値</param>
    /// <param name="position">参照の構文位置</param>
    /// <returns>参照が定義値の式の中にあれば true</returns>
    private static bool IsOwn(ReachingDefinition definition, int position) =>
        definition.Value.Syntax.Span.Contains(position);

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
