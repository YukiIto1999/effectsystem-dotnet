using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>定義値の式の形から決める null の有無の証明</summary>
/// <remarks>
/// null か null でないかを式の形から証明できた場合だけ決める規則
/// nullable の注釈と変数の型と呼出しの戻り値は証明に使わない規則
/// </remarks>
internal static class ValueNullness
{
    /// <summary>変数へ到達する定義値と開始時の値から決まる null の有無</summary>
    /// <param name="values">変数へ到達する定義値</param>
    /// <param name="incoming">呼出し時の値の状態</param>
    /// <returns>null かもしれない呼出し時の値が届かず、全ての定義値と null でないと確かめた呼出し時の値が同じ状態と証明できた場合だけその状態で、他は決められない状態</returns>
    internal static NullState Of(IReadOnlyCollection<IOperation> values, IncomingState incoming) =>
        incoming switch
        {
            IncomingState.Unfiltered => NullState.Unknown,
            IncomingState.Present => values.Count == 0
                ? NullState.Present
                : Combine(ClassifyAll(values), NullState.Present),
            _ => ClassifyAll(values),
        };

    /// <summary>定義値から null の経路を除いた値</summary>
    /// <param name="values">変数へ到達する定義値</param>
    /// <returns>null と証明できた定義値を除き、null の腕を含む条件式と switch 式は null でない腕へ展開した定義値</returns>
    internal static List<IOperation> WithoutNull(IEnumerable<IOperation> values)
    {
        var present = new List<IOperation>();
        foreach (var value in values)
            AddPresent(value, present);

        return present;
    }

    /// <summary>定義値一つから null の経路を除いた値の追加</summary>
    /// <param name="value">変数へ到達する定義値</param>
    /// <param name="present">null でない値の格納先</param>
    private static void AddPresent(IOperation value, List<IOperation> present)
    {
        var state = Classify(value);
        if (state == NullState.Null)
            return;

        var branches = BranchesOf(value);
        if (state == NullState.Present || branches.IsDefaultOrEmpty)
        {
            present.Add(value);
            return;
        }

        foreach (var branch in branches)
            AddPresent(branch, present);
    }

    /// <summary>定義値の式の null の有無の証明</summary>
    /// <param name="value">変数へ到達する定義値</param>
    /// <returns>null 定数と nullable の既定値だけが null で、delegate の生成と値型と null でない定数と構築だけが null でなく、他は決められない状態</returns>
    private static NullState Classify(IOperation value)
    {
        if (value.ConstantValue is { HasValue: true } constant)
            return constant.Value is null ? NullState.Null : NullState.Present;

        var inner = Unconverted(value);
        if (!ReferenceEquals(inner, value))
            return Classify(inner);

        switch (value)
        {
            case IConditionalOperation or ISwitchExpressionOperation:
                return ClassifyAll(BranchesOf(value));
            case IAnonymousFunctionOperation or IDelegateCreationOperation:
                return NullState.Present;
            case IDefaultValueOperation when IsNullableValueType(value.Type):
                return NullState.Null;
            case IObjectCreationOperation:
                return IsNullableValueType(value.Type) ? NullState.Unknown : NullState.Present;
            default:
                return value.Type is { IsValueType: true } type && !IsNullableValueType(type)
                    ? NullState.Present
                    : NullState.Unknown;
        }
    }

    /// <summary>複数の式の全てから決まる null の有無</summary>
    /// <param name="values">定義値か選択式の腕</param>
    /// <returns>全ての式が同じ状態ならその状態で、異なるか式が無ければ決められない状態</returns>
    private static NullState ClassifyAll(IEnumerable<IOperation> values)
    {
        NullState? merged = null;
        foreach (var value in values)
        {
            var state = Classify(value);
            merged = merged is { } previous ? Combine(previous, state) : state;
            if (merged == NullState.Unknown)
                break;
        }

        return merged ?? NullState.Unknown;
    }

    /// <summary>二つの状態の合流</summary>
    /// <param name="first">先行する状態</param>
    /// <param name="second">後続する状態</param>
    /// <returns>同じ状態ならその状態で、異なれば決められない状態</returns>
    private static NullState Combine(NullState first, NullState second) =>
        first == second ? first : NullState.Unknown;

    /// <summary>括弧と null の有無を変えない組み込みの変換を外した式</summary>
    /// <param name="operation">外す対象の式</param>
    /// <returns>利用側の変換演算子と <c>as</c> による変換は外さず残した式</returns>
    internal static IOperation Unconverted(IOperation operation)
    {
        while (true)
        {
            switch (operation)
            {
                case IParenthesizedOperation parenthesized:
                    operation = parenthesized.Operand;
                    break;
                case IConversionOperation { OperatorMethod: null, IsTryCast: false } conversion:
                    operation = conversion.Operand;
                    break;
                default:
                    return operation;
            }
        }
    }

    /// <summary>選択式が値にし得る腕</summary>
    /// <param name="value">選択式候補の式</param>
    /// <returns>条件式の両腕か switch 式の全ての腕で、選択式でなければ空の配列</returns>
    private static ImmutableArray<IOperation> BranchesOf(IOperation value) =>
        Unconverted(value) switch
        {
            IConditionalOperation { WhenFalse: { } whenFalse } conditional =>
            [
                conditional.WhenTrue,
                whenFalse,
            ],
            ISwitchExpressionOperation selection => [.. selection.Arms.Select(arm => arm.Value)],
            _ => [],
        };

    /// <summary>型が nullable な値型である判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns><c>Nullable&lt;T&gt;</c> なら true</returns>
    private static bool IsNullableValueType(ITypeSymbol? type) =>
        type?.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
}
