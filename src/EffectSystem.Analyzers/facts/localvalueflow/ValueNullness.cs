using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>定義値の式の形と確認済みの区別から決める null の有無の証明</summary>
/// <remarks>
/// null か null でないかを式の形か、合体代入が代入先の null でないことを確かめた経路の記録か、呼出し側が確かめた開始時の値から証明できた場合だけ決める規則
/// 変数の参照は、共有の問合せが参照の位置で証明できた場合だけ決め、問合せが無ければ型だけから決める規則
/// nullable の注釈と呼出しの戻り値は証明に使わない規則
/// </remarks>
internal static class ValueNullness
{
    /// <summary>変数へ到達する定義値と開始時の値から決まる null の有無</summary>
    /// <param name="values">変数へ到達する定義値</param>
    /// <param name="incoming">呼出し時の値の状態</param>
    /// <param name="oracle">定義値が参照する変数の null の有無を問い合わせる共有の問合せで、式の形だけから決めるなら null</param>
    /// <returns>null かもしれない呼出し時の値が届かず、全ての定義値と確認済みの呼出し時の値が同じ状態と証明できた場合だけその状態で、他は決められない状態</returns>
    internal static NullState Of(
        IReadOnlyList<ReachingDefinition> values,
        IncomingState incoming,
        ReachingNullOracle? oracle
    ) =>
        incoming switch
        {
            IncomingState.Unfiltered => NullState.Unknown,
            IncomingState.None => ClassifyAll(values, oracle),
            _ => values.Count == 0
                ? OfIncoming(incoming)
                : Combine(ClassifyAll(values, oracle), OfIncoming(incoming)),
        };

    /// <summary>確認済みの呼出し時の値の null の有無</summary>
    /// <param name="incoming">届く呼出し時の値の状態</param>
    /// <returns>null でないと確かめた状態なら null でない状態で、null と確かめた状態なら null の状態で、他は決められない状態</returns>
    private static NullState OfIncoming(IncomingState incoming) =>
        incoming switch
        {
            IncomingState.Present => NullState.Present,
            IncomingState.Null => NullState.Null,
            _ => NullState.Unknown,
        };

    /// <summary>代入先が null でなかった経路に残る定義値</summary>
    /// <param name="values">合体代入の直前に代入先の変数へ到達する定義値</param>
    /// <param name="oracle">定義値が参照する変数の null の有無を問い合わせる共有の問合せで、式の形だけから決めるなら null</param>
    /// <returns>null と証明できた定義値を除き、null の腕を含む条件式と switch 式は null でない腕へ展開した、全てが確認済みの定義値</returns>
    internal static List<ReachingDefinition> WithoutNull(
        IReadOnlyList<ReachingDefinition> values,
        ReachingNullOracle? oracle
    )
    {
        var present = new List<ReachingDefinition>(values.Count);
        for (var index = 0; index < values.Count; index++)
            AddPresent(values[index].Value, oracle, present);

        return present;
    }

    /// <summary>定義値一つから null の経路を除いた確認済みの定義値の追加</summary>
    /// <param name="value">変数へ到達する定義値</param>
    /// <param name="oracle">定義値が参照する変数の null の有無を問い合わせる共有の問合せで、式の形だけから決めるなら null</param>
    /// <param name="present">null でない値の格納先</param>
    private static void AddPresent(
        IOperation value,
        ReachingNullOracle? oracle,
        List<ReachingDefinition> present
    )
    {
        var state = Classify(value, oracle);
        if (state == NullState.Null)
            return;

        if (state != NullState.Present)
        {
            switch (Unconverted(value))
            {
                case IConditionalOperation { WhenFalse: { } whenFalse } conditional:
                    AddPresent(conditional.WhenTrue, oracle, present);
                    AddPresent(whenFalse, oracle, present);
                    return;
                case ISwitchExpressionOperation { Arms.IsEmpty: false } selection:
                    foreach (var arm in selection.Arms)
                        AddPresent(arm.Value, oracle, present);

                    return;
                default:
                    break;
            }
        }

        present.Add(new ReachingDefinition(value, Present: true));
    }

    /// <summary>式の形と変数の参照の位置の答えから決める null の有無の証明</summary>
    /// <param name="value">定義値か実引数の式</param>
    /// <param name="oracle">式が参照する変数の null の有無を問い合わせる共有の問合せで、式の形と型だけから決めるなら null</param>
    /// <returns>null 定数と nullable の既定値だけが null で、delegate の生成と値型と null でない定数と構築だけが null でなく、条件式と switch 式は全ての腕から決め、値型でない変数の参照は問合せの答えで、他は決められない状態</returns>
    internal static NullState Classify(IOperation value, ReachingNullOracle? oracle = null)
    {
        if (value.ConstantValue is { HasValue: true } constant)
            return constant.Value is null ? NullState.Null : NullState.Present;

        var inner = Unconverted(value);
        if (!ReferenceEquals(inner, value))
            return Classify(inner, oracle);

        switch (value)
        {
            case IConditionalOperation conditional:
                return ClassifyConditional(conditional, oracle);
            case ISwitchExpressionOperation selection:
                return ClassifySwitch(selection, oracle);
            case IAnonymousFunctionOperation or IDelegateCreationOperation:
                return NullState.Present;
            case IDefaultValueOperation when IsNullableValueType(value.Type):
                return NullState.Null;
            case IObjectCreationOperation:
                return IsNullableValueType(value.Type) ? NullState.Unknown : NullState.Present;
            default:
                return ClassifyVariable(value, oracle);
        }
    }

    /// <summary>型と変数の参照の位置の答えから決める null の有無</summary>
    /// <param name="value">式の形から決まらなかった定義値か実引数の式</param>
    /// <param name="oracle">式が参照する変数の null の有無を問い合わせる共有の問合せで、型だけから決めるなら null</param>
    /// <returns>nullable でない値型なら null でなく、ローカル変数か引数の参照なら問合せの答えで、他は決められない状態</returns>
    private static NullState ClassifyVariable(IOperation value, ReachingNullOracle? oracle)
    {
        if (value.Type is { IsValueType: true } type && !IsNullableValueType(type))
            return NullState.Present;

        ISymbol? variable = value switch
        {
            ILocalReferenceOperation local => local.Local,
            IParameterReferenceOperation parameter => parameter.Parameter,
            _ => null,
        };
        return oracle is not null && variable is not null
            ? oracle.StateAt(variable, value.Syntax.SpanStart)
            : NullState.Unknown;
    }

    /// <summary>条件式の両腕から決まる null の有無</summary>
    /// <param name="conditional">条件式</param>
    /// <param name="oracle">腕が参照する変数の null の有無を問い合わせる共有の問合せで、式の形だけから決めるなら null</param>
    /// <returns>両腕が同じ状態ならその状態で、異なるか else の無い条件なら決められない状態</returns>
    private static NullState ClassifyConditional(
        IConditionalOperation conditional,
        ReachingNullOracle? oracle
    )
    {
        if (conditional.WhenFalse is not { } whenFalse)
            return NullState.Unknown;

        var whenTrue = Classify(conditional.WhenTrue, oracle);
        return whenTrue == NullState.Unknown
            ? whenTrue
            : Combine(whenTrue, Classify(whenFalse, oracle));
    }

    /// <summary>switch 式の全ての腕から決まる null の有無</summary>
    /// <param name="selection">switch 式</param>
    /// <param name="oracle">腕が参照する変数の null の有無を問い合わせる共有の問合せで、式の形だけから決めるなら null</param>
    /// <returns>全ての腕が同じ状態ならその状態で、異なるか腕が無ければ決められない状態</returns>
    private static NullState ClassifySwitch(
        ISwitchExpressionOperation selection,
        ReachingNullOracle? oracle
    )
    {
        NullState? merged = null;
        foreach (var arm in selection.Arms)
        {
            var state = Classify(arm.Value, oracle);
            merged = merged is { } previous ? Combine(previous, state) : state;
            if (merged == NullState.Unknown)
                break;
        }

        return merged ?? NullState.Unknown;
    }

    /// <summary>到達する全ての定義値から決まる null の有無</summary>
    /// <param name="definitions">変数へ到達する定義値</param>
    /// <param name="oracle">定義値が参照する変数の null の有無を問い合わせる共有の問合せで、式の形だけから決めるなら null</param>
    /// <returns>確認済みの定義値は null でないとして、全ての定義値が同じ状態ならその状態で、異なるか定義値が無ければ決められない状態</returns>
    private static NullState ClassifyAll(
        IReadOnlyList<ReachingDefinition> definitions,
        ReachingNullOracle? oracle
    )
    {
        NullState? merged = null;
        for (var index = 0; index < definitions.Count; index++)
        {
            var definition = definitions[index];
            var state = definition.Present ? NullState.Present : Classify(definition.Value, oracle);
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

    /// <summary>型が nullable な値型である判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns><c>Nullable&lt;T&gt;</c> なら true</returns>
    private static bool IsNullableValueType(ITypeSymbol? type) =>
        type?.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
}
