using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>Deadline 由来の遅延の流れを追う一つの呼出し単位</summary>
/// <param name="symbol">単位を表す symbol</param>
/// <param name="roots">単位の本体を構成する operation</param>
/// <param name="function">最上位の単位では <c>null</c> となる入れ子の関数の operation</param>
internal sealed class DeadlineUnit(
    ISymbol symbol,
    ImmutableArray<IOperation> roots,
    IOperation? function)
{
    /// <summary>単位を表す symbol</summary>
    /// <value>method・local function・匿名関数・field・property のいずれか</value>
    internal ISymbol Symbol { get; } = symbol;

    /// <summary>単位の本体を構成する operation</summary>
    /// <value>本体の operation 群</value>
    internal ImmutableArray<IOperation> Roots { get; } = roots;

    /// <summary>入れ子の関数を表す operation</summary>
    /// <value>最上位の単位では <c>null</c> となる local function か匿名関数の operation</value>
    internal IOperation? Function { get; } = function;

    /// <summary>単位が宣言する引数</summary>
    /// <value>method 系以外の単位では空となる引数の列</value>
    internal ImmutableArray<IParameterSymbol> Parameters { get; } =
        symbol is IMethodSymbol method ? method.Parameters : ImmutableArray<IParameterSymbol>.Empty;

    /// <summary>入れ子の関数が単位かの判定</summary>
    /// <value>local function か匿名関数なら true</value>
    internal bool IsNested => Function is not null;

    /// <summary>入れ子の関数を含む本体の全 operation</summary>
    /// <returns>評価順に並べた本体と全ての子孫</returns>
    internal IEnumerable<IOperation> Operations() => Roots.SelectMany(root => root.DescendantsAndSelf());

    /// <summary>引数の単位内での序数</summary>
    /// <param name="parameter">位置を調べる引数</param>
    /// <returns>単位の引数でなければ -1 となる序数</returns>
    internal int OrdinalOf(IParameterSymbol parameter)
    {
        for (var index = 0; index < Parameters.Length; index++)
        {
            if (SymbolEqualityComparer.Default.Equals(Parameters[index], parameter))
                return index;
        }

        return -1;
    }
}
