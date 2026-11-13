using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>呼出しの実引数か演算子の被演算子を呼出し先の引数へ対応づける記録</summary>
/// <param name="Value">呼出し先の引数へ渡る式</param>
/// <param name="Parameter">式が対応する呼出し先の引数</param>
internal readonly record struct CallArgument(IOperation Value, IParameterSymbol? Parameter)
{
    /// <summary>呼出しの実引数の記録への変換</summary>
    /// <param name="arguments">呼出しの実引数</param>
    /// <returns>実引数と対応する引数を持つ記録の列</returns>
    internal static ImmutableArray<CallArgument> From(
        ImmutableArray<IArgumentOperation> arguments
    ) => [.. arguments.Select(argument => new CallArgument(argument.Value, argument.Parameter))];

    /// <summary>演算子と変換が呼ぶ method の引数へ被演算子を対応づけた記録</summary>
    /// <param name="operation">演算子か変換の operation</param>
    /// <param name="method">operation が呼ぶ演算子の method</param>
    /// <returns>被演算子を引数の位置順に対応づけた記録の列</returns>
    internal static ImmutableArray<CallArgument> Operands(
        IOperation operation,
        IMethodSymbol method
    ) =>
        operation switch
        {
            IBinaryOperation binary =>
            [
                Of(binary.LeftOperand, method, 0),
                Of(binary.RightOperand, method, 1),
            ],
            ICompoundAssignmentOperation compound =>
            [
                Of(compound.Target, method, 0),
                Of(compound.Value, method, 1),
            ],
            IUnaryOperation unary => [Of(unary.Operand, method, 0)],
            IConversionOperation conversion => [Of(conversion.Operand, method, 0)],
            _ => [],
        };

    /// <summary>被演算子と演算子の引数の対応</summary>
    /// <param name="value">被演算子の式</param>
    /// <param name="method">演算子の method</param>
    /// <param name="ordinal">引数の位置</param>
    /// <returns>引数が無ければ引数を持たない記録となる位置の引数を持つ記録</returns>
    private static CallArgument Of(IOperation value, IMethodSymbol method, int ordinal) =>
        new(value, ordinal < method.Parameters.Length ? method.Parameters[ordinal] : null);
}
