using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>factory の呼出しが delegate 値の解決に残す呼出し文脈</summary>
/// <param name="call">factory を呼ぶ呼出しか getter の参照か演算子</param>
/// <param name="method">呼び出される factory の method か getter か演算子</param>
/// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
/// <param name="caller">最上位の呼出しなら <c>null</c> となる呼出しの式を含む factory の文脈</param>
internal sealed class DelegateFrame(
    IOperation call,
    IMethodSymbol method,
    ImmutableArray<CallArgument> arguments,
    DelegateFrame? caller
)
{
    /// <summary>factory を呼ぶ呼出し</summary>
    /// <value>同じ呼出しの再帰的な展開を打ち切る識別に使う呼出しか getter の参照か演算子</value>
    internal IOperation Call { get; } = call;

    /// <summary>呼び出される factory</summary>
    /// <value>delegate を返す method か getter か演算子</value>
    internal IMethodSymbol Method { get; } = method;

    /// <summary>呼出しの実引数</summary>
    /// <value>factory の引数へ束縛する式</value>
    internal ImmutableArray<CallArgument> Arguments { get; } = arguments;

    /// <summary>呼出しの式を含む文脈</summary>
    /// <value>最上位の呼出しなら null となる実引数を評価する文脈</value>
    internal DelegateFrame? Caller { get; } = caller;

    /// <summary>引数に束縛された実引数</summary>
    /// <param name="parameter">factory の引数</param>
    /// <returns>この呼出しが束縛しない引数なら <c>null</c> となる実引数</returns>
    internal CallArgument? ArgumentFor(IParameterSymbol parameter) =>
        Arguments
            .Where(argument =>
                argument.Parameter is { } bound
                && SymbolEqualityComparer.Default.Equals(
                    bound.OriginalDefinition,
                    parameter.OriginalDefinition
                )
            )
            .Select(argument => (CallArgument?)argument)
            .FirstOrDefault();
}
