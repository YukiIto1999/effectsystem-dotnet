using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts;

/// <summary>operation 再帰走査の探索経路規則</summary>
internal static class OperationTraversalFacts
{
    /// <summary>探索分岐へ渡す訪問済み symbol 集合の複製</summary>
    /// <typeparam name="TSymbol">探索対象のシンボル型</typeparam>
    /// <param name="visited">複製元の訪問済み集合</param>
    /// <returns>同じ symbol を含む独立した集合</returns>
    internal static HashSet<TSymbol> CopyVisitedSymbols<TSymbol>(HashSet<TSymbol> visited)
        where TSymbol : class, ISymbol => new(visited, SymbolEqualityComparer.Default);

    /// <summary>conversion を透過対象に含める operation 包装の除去</summary>
    /// <param name="operation">包装を取り除く operation</param>
    /// <returns>変換対象まで露出した operation</returns>
    internal static IOperation UnwrapConversionsAndParentheses(IOperation operation)
    {
        while (operation is IConversionOperation or IParenthesizedOperation)
        {
            operation = operation switch
            {
                IConversionOperation conversion => conversion.Operand,
                IParenthesizedOperation parenthesized => parenthesized.Operand,
                _ => operation,
            };
        }

        return operation;
    }

    /// <summary>conversion を保持する parentheses 包装の除去</summary>
    /// <param name="operation">括弧包装を取り除く operation</param>
    /// <returns>括弧の内側にある operation</returns>
    internal static IOperation UnwrapParentheses(IOperation operation)
    {
        while (operation is IParenthesizedOperation parenthesized)
            operation = parenthesized.Operand;

        return operation;
    }

    /// <summary>operation を直接含む入れ子の関数</summary>
    /// <param name="operation">所属先を調べる operation</param>
    /// <returns>該当しなければ <c>null</c> となる最も内側の匿名関数か local function</returns>
    internal static IOperation? EnclosingFunction(IOperation operation)
    {
        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            if (current is IAnonymousFunctionOperation or ILocalFunctionOperation)
                return current;
        }

        return null;
    }
}
