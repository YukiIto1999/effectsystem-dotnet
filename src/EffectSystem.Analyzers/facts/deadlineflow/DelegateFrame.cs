using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>呼出し先の本体の式が引数を実引数の式へ辿るために残す呼出し文脈</summary>
/// <param name="call">呼出し先を呼ぶ呼出しか getter の参照か演算子か呼出しの箇所の operation</param>
/// <param name="method">呼び出される factory の method か getter か演算子か匿名関数か local function か method</param>
/// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
/// <param name="caller">最上位の呼出しなら <c>null</c> となる呼出しの式を含む本体の呼出し文脈</param>
/// <param name="lexical">呼出し先が匿名関数か local function で作られた文脈が根か不明なら <c>null</c> となる呼出し先を作った本体の呼出し文脈</param>
internal sealed partial class DelegateFrame(
    IOperation call,
    IMethodSymbol method,
    ImmutableArray<CallArgument> arguments,
    DelegateFrame? caller,
    DelegateFrame? lexical
)
{
    /// <summary>呼出し先を呼ぶ呼出し</summary>
    /// <value>同じ呼出しの再帰的な展開を打ち切る識別に使う呼出しか getter の参照か演算子か呼出しの箇所の operation</value>
    internal IOperation Call { get; } = call;

    /// <summary>呼び出される呼出し先</summary>
    /// <value>delegate を返す method か getter か演算子か匿名関数か local function か method</value>
    internal IMethodSymbol Method { get; } = method;

    /// <summary>呼出しの実引数</summary>
    /// <value>呼出し先の引数へ束縛する式</value>
    internal ImmutableArray<CallArgument> Arguments { get; } = arguments;

    /// <summary>呼出しの式を含む文脈</summary>
    /// <value>最上位の呼出しなら null となる実引数の式を含む本体の呼出し文脈</value>
    internal DelegateFrame? Caller { get; } = caller;

    /// <summary>呼出し先を作った本体の文脈</summary>
    /// <value>呼出し先の本体が捕捉する変数の引数を束縛する呼出し文脈で根の本体で作られたか不明なら null</value>
    internal DelegateFrame? Lexical { get; } = lexical;

    /// <summary>同じ呼出しを展開中の文脈の判定</summary>
    /// <param name="frame">展開中の呼出し文脈</param>
    /// <param name="call">展開しようとする呼出しか getter の参照か演算子か呼出しの箇所の operation</param>
    /// <returns>展開中の文脈の連鎖に同じ呼出しがある場合に true</returns>
    internal static bool Involves(DelegateFrame? frame, IOperation call)
    {
        for (var current = frame; current is not null; current = current.Caller)
        {
            if (ReferenceEquals(current.Call, call))
                return true;
        }

        return false;
    }

    /// <summary>連鎖の最も外側の呼出し文脈</summary>
    /// <param name="frame">内側の呼出し文脈</param>
    /// <returns>caller を持たない最後の呼出し文脈で連鎖が空なら <c>null</c></returns>
    internal static DelegateFrame? Outermost(DelegateFrame? frame)
    {
        var current = frame;
        while (current?.Caller is { } caller)
            current = caller;

        return current;
    }

    /// <summary>引数に束縛された実引数</summary>
    /// <param name="parameter">呼出し先の引数</param>
    /// <returns>この呼出しが束縛しない引数なら <c>null</c> となる実引数</returns>
    internal CallArgument? ArgumentFor(IParameterSymbol parameter) =>
        Arguments
            .Where(argument =>
                DeadlineOperationFacts.ParameterOf(argument, Method) is { } bound
                && SymbolEqualityComparer.Default.Equals(
                    bound.OriginalDefinition,
                    parameter.OriginalDefinition
                )
            )
            .Select(argument => (CallArgument?)argument)
            .FirstOrDefault();

    /// <summary>本体の式が参照する引数を束縛した呼出し文脈の探索</summary>
    /// <param name="parameter">本体の式が参照する引数</param>
    /// <returns>各呼出し文脈の lexical を先に辿ってから caller へ進み最初に引数を束縛した文脈とその実引数で束縛が無ければ <c>null</c></returns>
    internal (DelegateFrame Scope, CallArgument Argument)? BindingOf(IParameterSymbol parameter)
    {
        for (var current = this; current is not null; current = current.Caller)
        {
            for (var scope = current; scope is not null; scope = scope.Lexical)
            {
                if (scope.ArgumentFor(parameter) is { } argument)
                    return (scope, argument);
            }
        }

        return null;
    }
}
