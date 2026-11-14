using System.Collections.Immutable;
using EffectSystem.Analyzers.Facts.LocalValueFlow;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>呼出し文脈が束縛した実引数まで辿る delegate 値の null の有無の証明</summary>
/// <remarks>
/// 式の形と到達する定義値から証明できた場合だけ決め、見つかった呼出し先の有無は証明に使わない規則
/// field・property・追跡できない呼出しと戻り値の決まらない factory の結果は決められない状態とする規則
/// </remarks>
internal sealed partial class DelegateTargetResolver
{
    /// <summary>式が評価の直前に null か null でないかの判定</summary>
    /// <param name="value">調べる式</param>
    /// <param name="frame">式を含む本体の呼出し文脈で最上位の式なら null</param>
    /// <returns>証明できた場合だけ null か null でない状態で、他は決められない状態</returns>
    private NullState NullStateIn(IOperation value, DelegateFrame? frame)
    {
        var inner = ValueNullness.Unconverted(value);
        switch (inner)
        {
            case ILocalReferenceOperation:
                return ReachingDefinitions.NullStateOf(inner, EntriesOf(frame));
            case IParameterReferenceOperation parameter:
                return NullStateOfParameter(parameter, frame);
            case ICoalesceOperation coalesce:
                return NullStateOfCoalesce(coalesce.Value, coalesce.WhenNull, frame);
            case ICoalesceAssignmentOperation assigned:
                return NullStateOfCoalesce(assigned.Target, assigned.Value, frame);
            case IInvocationOperation invocation
                when TryGetFactory(invocation.TargetMethod, out var unit):
                return NullStateOfReturns(
                    unit,
                    invocation,
                    invocation.TargetMethod,
                    CallArgument.From(invocation.Arguments),
                    frame
                );
            default:
                return ValueNullness.Classify(inner);
        }
    }

    /// <summary>引数の参照が評価の直前に null か null でないかの判定</summary>
    /// <param name="reference">引数の参照</param>
    /// <param name="frame">参照を含む本体の呼出し文脈で最上位の式なら null</param>
    /// <returns>到達する定義値と束縛した実引数から証明できた状態で、本体が引数へ書込まず別名でもなければ位置を追えなくても実引数の状態</returns>
    private NullState NullStateOfParameter(
        IParameterReferenceOperation reference,
        DelegateFrame? frame
    )
    {
        var parameter = reference.Parameter;
        var state = ReachingDefinitions.NullStateOf(reference, EntriesOf(frame));
        if (state != NullState.Unknown || VariableWriteIndex.IsAlias(parameter))
            return state;

        var root = DeadlineOperationFacts.Topmost(reference);
        return VariableWriteIndex.Of(root, parameter).Items.Count == 0
            ? BoundNullState(parameter, frame)
            : state;
    }

    /// <summary><c>??</c> か合体代入の結果が null か null でないかの判定</summary>
    /// <param name="existing">null でなければ残る左辺か合体代入の代入先</param>
    /// <param name="replacement">左辺が null のときだけ評価される右辺</param>
    /// <param name="frame">式を含む本体の呼出し文脈で最上位の式なら null</param>
    /// <returns>左辺か右辺のいずれかが null でないと証明できれば null でない状態で、他は決められない状態</returns>
    private NullState NullStateOfCoalesce(
        IOperation existing,
        IOperation replacement,
        DelegateFrame? frame
    ) =>
        NullStateIn(replacement, frame) == NullState.Present
        || NullStateIn(existing, frame) == NullState.Present
            ? NullState.Present
            : NullState.Unknown;

    /// <summary>source の factory の呼出しの結果が null か null でないかの判定</summary>
    /// <param name="unit">factory の単位</param>
    /// <param name="call">factory を呼ぶ呼出し</param>
    /// <param name="method">呼び出される factory の method</param>
    /// <param name="arguments">呼出しの実引数</param>
    /// <param name="frame">呼出しを含む本体の呼出し文脈で最上位の式なら null</param>
    /// <returns>全ての戻り値を呼出しの文脈で調べて同じ状態と証明できた場合だけその状態で、戻り値が無いか呼出しの再帰か異なる状態を含めば決められない状態</returns>
    private NullState NullStateOfReturns(
        DeadlineUnit unit,
        IOperation call,
        IMethodSymbol method,
        ImmutableArray<CallArgument> arguments,
        DelegateFrame? frame
    )
    {
        if (DelegateFrame.Involves(frame, call))
            return NullState.Unknown;

        var inner = new DelegateFrame(call, method, arguments, frame, null);
        NullState? merged = null;
        foreach (var returned in ReturnedValues(unit))
        {
            var state = NullStateIn(returned, inner);
            if (state == NullState.Unknown || (merged is { } previous && previous != state))
                return NullState.Unknown;

            merged = state;
        }

        return merged ?? NullState.Unknown;
    }

    /// <summary>呼出し文脈が束縛した実引数から引数の呼出し時の値の開始状態を決める問合せ</summary>
    /// <param name="frame">本体の呼出し文脈で最上位の本体なら null</param>
    /// <returns>最上位の本体なら全ての引数を未確認とする null で、他は文脈の束縛から決める問合せ</returns>
    private FrameEntries? EntriesOf(DelegateFrame? frame) =>
        frame is null ? null : new FrameEntries(this, frame);

    /// <summary>呼出し文脈が引数へ束縛した実引数の null の有無の判定</summary>
    /// <param name="parameter">本体が参照する引数</param>
    /// <param name="frame">本体の呼出し文脈で最上位の本体なら null</param>
    /// <returns>束縛した実引数を呼出し元の文脈で調べた状態で、束縛が無ければ決められない状態</returns>
    private NullState BoundNullState(IParameterSymbol parameter, DelegateFrame? frame) =>
        frame?.BindingOf(parameter) is { } binding
            ? NullStateIn(binding.Argument.Value, binding.Scope.Caller)
            : NullState.Unknown;

    /// <summary>呼出し文脈が引数へ束縛した実引数が null でないと証明できるかで決める引数の呼出し時の値の開始状態</summary>
    /// <param name="resolver">束縛した実引数の null の有無を調べる解決器</param>
    /// <param name="frame">本体の呼出し文脈</param>
    private sealed class FrameEntries(DelegateTargetResolver resolver, DelegateFrame frame)
        : IParameterEntries
    {
        /// <inheritdoc />
        public IncomingState EntryOf(IParameterSymbol parameter) =>
            !VariableWriteIndex.IsAlias(parameter)
            && resolver.BoundNullState(parameter, frame) == NullState.Present
                ? IncomingState.Present
                : IncomingState.Unfiltered;
    }
}
