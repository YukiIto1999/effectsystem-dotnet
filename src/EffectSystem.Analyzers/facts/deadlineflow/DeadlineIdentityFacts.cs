using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.LocalValueFlow.LocalValueFlowFacts;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>下流へ渡す Deadline が受け取った Deadline そのものかの判定</summary>
internal static class DeadlineIdentityFacts
{
    /// <summary>値が受け取った Deadline の別名か、それらの条件選択だけかの判定</summary>
    /// <param name="value">下流へ渡す Deadline の式</param>
    /// <param name="symbols">Deadline の symbol 照合器</param>
    /// <returns>Deadline 型の引数の参照だけから成る場合に true。構築、default、with、呼出し、field は false</returns>
    internal static bool PreservesIncoming(IOperation value, DeadlineSymbols symbols) =>
        Preserves(value, symbols, new HashSet<ISymbol>(SymbolEqualityComparer.Default));

    /// <summary>値の形に応じた同一性の再帰判定</summary>
    /// <param name="value">判定する式</param>
    /// <param name="symbols">Deadline の symbol 照合器</param>
    /// <param name="visiting">評価中のローカル変数</param>
    /// <returns>受け取った Deadline の同一性を保つ場合に true</returns>
    private static bool Preserves(IOperation value, DeadlineSymbols symbols, HashSet<ISymbol> visiting)
    {
        switch (OperationTraversalFacts.UnwrapConversionsAndParentheses(value))
        {
            case IParameterReferenceOperation parameter:
                return symbols.IsDeadline(parameter.Parameter.Type);
            case ILocalReferenceOperation local:
                return PreservesLocal(local, symbols, visiting);
            case IConditionalOperation { WhenFalse: { } whenFalse } conditional:
                return Preserves(conditional.WhenTrue, symbols, visiting) &&
                    Preserves(whenFalse, symbols, visiting);
            default:
                return false;
        }
    }

    /// <summary>ローカル変数へ到達する全ての値の同一性判定</summary>
    /// <param name="reference">ローカル変数の参照</param>
    /// <param name="symbols">Deadline の symbol 照合器</param>
    /// <param name="visiting">評価中のローカル変数</param>
    /// <returns>到達する値が全て受け取った Deadline の同一性を保つ場合に true</returns>
    private static bool PreservesLocal(
        ILocalReferenceOperation reference,
        DeadlineSymbols symbols,
        HashSet<ISymbol> visiting)
    {
        if (!visiting.Add(reference.Local))
            return true;

        try
        {
            var values = ReachingLocalValues(
                reference.Local,
                DeadlineOperationFacts.Topmost(reference),
                reference.Syntax.SpanStart);
            return values.Count > 0 && values.All(value => Preserves(value, symbols, visiting));
        }
        finally
        {
            visiting.Remove(reference.Local);
        }
    }
}
