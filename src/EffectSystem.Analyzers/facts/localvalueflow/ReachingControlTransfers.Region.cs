using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>try と解放の領域が持つ制御移譲と例外の作業状態</summary>
internal sealed partial class ReachingControlTransfers
{
    /// <summary>領域が catch の入力となる例外を受けるかの区別</summary>
    private enum RegionKind
    {
        /// <summary>例外を受けず囲む領域へ渡す暗黙の解放の領域</summary>
        Cleanup,

        /// <summary>本体と handler から移る例外を catch と finally のために受ける try の領域</summary>
        Try,
    }

    /// <summary>この所有者だけが更新する領域を出る制御移譲と例外の作業状態</summary>
    /// <param name="scope">この領域を所有する構文の範囲</param>
    /// <param name="enclosing">この領域を囲む領域</param>
    /// <param name="kind">例外を受ける try か受けない解放かの構築時の区別</param>
    private sealed class Region(TextSpan scope, Region? enclosing, RegionKind kind)
    {
        /// <summary>領域を出た後に解析する分岐と return の記録</summary>
        private List<Departure>? _departures;

        /// <summary>現在の区間で例外へ移った状態の合流</summary>
        /// <remarks>null は区間の中でまだ例外へ移る状態がないこと</remarks>
        private FlowState? _thrown;

        /// <summary>この領域を所有する構文の範囲</summary>
        /// <value>領域の外へ出る分岐先の判定に使う source の範囲</value>
        internal TextSpan Scope { get; } = scope;

        /// <summary>この領域を囲む最も内側の領域</summary>
        /// <value>囲む領域か最も外側を示す null</value>
        internal Region? Enclosing { get; } = enclosing;

        /// <summary>領域を出る分岐か return の記録</summary>
        /// <param name="departure">移譲する分岐か return</param>
        internal void AddDeparture(Departure departure) => (_departures ??= []).Add(departure);

        /// <summary>領域の終了後に解析する移譲の記録の所有権の引渡し</summary>
        /// <returns>領域を出た分岐と return か、移譲がなければ null</returns>
        /// <remarks>引渡しの後は領域が記録を保持せず受け取った側だけが読む記録</remarks>
        internal List<Departure>? TakeDepartures()
        {
            var taken = _departures;
            _departures = null;
            return taken;
        }

        /// <summary>例外が発生する地点の状態の追加</summary>
        /// <param name="state">例外が発生する直前か発生させる評価の operand の評価後の状態</param>
        /// <returns>try の領域が状態を受けたなら true、解放の領域が受けず囲む領域へ渡すなら false</returns>
        internal bool AddThrown(FlowState state)
        {
            if (kind != RegionKind.Try)
                return false;
            _thrown = _thrown is null ? state : FlowStateMerger.Merge(_thrown, state);
            return true;
        }

        /// <summary>現在の区間の例外へ移った状態の引渡しと次の区間の開始</summary>
        /// <returns>区間で例外へ移った状態の合流か、移る状態がなければ到達しない状態</returns>
        internal FlowState TakeThrown()
        {
            var taken = _thrown ?? new FlowState([], false);
            _thrown = null;
            return taken;
        }
    }

    /// <summary>try か解放の領域を出る分岐か return の記録</summary>
    /// <param name="Operation">移譲する分岐か return</param>
    /// <param name="State">移譲する直前の状態</param>
    private readonly record struct Departure(IOperation Operation, FlowState State);
}
