using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>source の分岐先へ届く定義が増えなくなるまでの到達解析</summary>
/// <param name="target">追跡する変数か自身の storage</param>
/// <param name="beforePosition">評価前の状態を観測する構文位置</param>
/// <param name="oracle">他の変数の null の有無を共有して問い合わせる、解析の循環を打ち切る問合せで、単独の解析なら null</param>
internal sealed class ReachingLocalValueAnalysis(
    ISymbol target,
    int beforePosition,
    ReachingNullOracle? oracle = null
)
{
    /// <summary>指定位置に届く状態の観測</summary>
    private readonly ReachingFlowQuery _query = new(beforePosition);

    /// <summary>解析する本体の起点</summary>
    private IOperation? _root;

    /// <summary>他の変数の null の有無の問合せ</summary>
    private ReachingNullOracle? _oracle = oracle;

    /// <summary>対象の変数への全ての書込みを位置で追える判定の結果</summary>
    private bool? _tracked;

    /// <summary>分岐先と loop の戻り辺の到達状態</summary>
    /// <value>この解析だけが所有する合流点</value>
    internal ReachingControlTransfers Transfers { get; } = new();

    /// <summary>本体の開始状態</summary>
    /// <returns>引数だけが呼出し時の値を持ち、その値の null の有無は未確認の状態</returns>
    internal FlowState StartState() =>
        new([], true, target is IParameterSymbol ? IncomingState.Unfiltered : IncomingState.None);

    /// <summary>制御フローが保持する source 本体の解析</summary>
    /// <param name="controlFlowGraph">解析する本体の制御フロー</param>
    /// <returns>指定位置へ到達する source の値</returns>
    internal List<IOperation> Analyze(ControlFlowGraph controlFlowGraph) =>
        AnalyzeRoot(controlFlowGraph.OriginalOperation, StartState()).Values;

    /// <summary>本体内の分岐と反復の固定点での到達状態の解析</summary>
    /// <param name="root">解析する source 本体</param>
    /// <param name="incoming">本体の開始状態</param>
    /// <returns>指定位置か全正常終了へ届く状態</returns>
    internal FlowState AnalyzeRoot(IOperation root, FlowState incoming)
    {
        _root = root;
        _query.Locate(root, Transfers);
        FlowState completed;
        do
        {
            Transfers.BeginPass();
            completed = AnalyzeOperation(root, incoming);
        } while (Transfers.Changed);
        return _query.Result(FlowStateMerger.Merge(completed, Transfers.Returns));
    }

    /// <summary>source operation の評価順序に従う状態の遷移</summary>
    /// <param name="operation">評価する operation</param>
    /// <param name="incoming">評価前の状態</param>
    /// <returns>次の operation へ進む経路の状態</returns>
    internal FlowState AnalyzeOperation(IOperation operation, FlowState incoming)
    {
        if (operation is ILabeledOperation label)
            incoming = Transfers.At(label.Label, incoming);
        _query.Observe(operation, incoming);
        if (IsSkippedFunction(operation))
            return incoming;
        var mayThrow = MayThrow(operation);
        if (mayThrow)
            Transfers.Throw(incoming);
        if (ReachingLocalBranchAnalysis.TryAnalyze(this, operation, incoming, out var branched))
            return branched;
        if (operation is ITryOperation guarded)
            return Transfers.AnalyzeTry(this, guarded, incoming);
        var state = AnalyzeChildren(operation, incoming);
        if (mayThrow && !ReferenceEquals(state, incoming))
            Transfers.Throw(state);
        if (operation is IBranchOperation or IReturnOperation)
        {
            Transfers.Depart(operation, state);
            return operation.Kind == OperationKind.YieldReturn ? state : new FlowState([], false);
        }
        if (operation is IThrowOperation)
        {
            Transfers.Throw(state);
            return new FlowState([], false);
        }
        return Write(operation, state);
    }

    /// <summary>operation 自身が対象へ書き込む値の適用</summary>
    /// <param name="operation">書込み候補の operation</param>
    /// <param name="state">operation の operand の評価後の状態</param>
    /// <returns>対象へ書き込む operation なら書込み後の状態、それ以外は入力の状態</returns>
    internal FlowState Write(IOperation operation, FlowState state) =>
        state.CanContinue
        && ReachingLocalValueTransfer.TryApply(target, operation, state, out var written)
            ? written
            : state;

    /// <summary>対象の変数への全ての書込みを位置で追えるかの判定</summary>
    /// <returns>参照の別名でないローカル変数か引数で、全ての書込みが宣言した関数の中の追える書込みで、観測位置も同じ関数の中なら true</returns>
    internal bool IsTracked() =>
        _tracked ??=
            target is ILocalSymbol or IParameterSymbol
            && _root is { } root
            && !VariableWriteIndex.IsAlias(target)
            && !VariableWriteIndex.Of(root, target).IsFlowInsensitiveAt(_query.Located ?? root);

    /// <summary>代入先の評価後の状態から合体代入が分ける二つの経路の合流</summary>
    /// <param name="operation">解析する合体代入</param>
    /// <param name="skipped">代入先の評価後で右辺の評価前の状態</param>
    /// <returns>代入先が null と証明できなければ null でない値が残る経路を含み、null でないと証明できなければ右辺を代入する経路を含む合流</returns>
    internal FlowState Coalesce(ICoalesceAssignmentOperation operation, FlowState skipped) =>
        Select(operation.Target, operation.Value, operation, skipped);

    /// <summary>左辺の評価後の状態から <c>??</c> が分ける二つの経路の合流</summary>
    /// <param name="operation">解析する <c>??</c></param>
    /// <param name="evaluated">左辺の評価後で右辺の評価前の状態</param>
    /// <returns>左辺が null と証明できなければ右辺を評価しない経路を含み、null でないと証明できなければ右辺を評価する経路を含む合流</returns>
    internal FlowState Coalesce(ICoalesceOperation operation, FlowState evaluated) =>
        Select(operation.Value, operation.WhenNull, null, evaluated);

    /// <summary>null なら右辺を評価する演算が分ける二つの経路の合流</summary>
    /// <param name="existing">null でなければ残る左辺か合体代入の代入先</param>
    /// <param name="replacement">左辺が null のときだけ評価される右辺</param>
    /// <param name="assignment">右辺を代入する合体代入で、代入しない <c>??</c> なら null</param>
    /// <param name="skipped">左辺の評価後で右辺の評価前の状態</param>
    /// <returns>左辺が null と証明できなければ右辺を評価しない経路を含み、null でないと証明できなければ右辺を評価する経路を含む合流</returns>
    /// <remarks>
    /// 右辺が評価されないと証明できる経路では観測位置を含む右辺だけを解析して例外などの移譲を作らない規則
    /// 左辺が他の変数なら解析の循環を打ち切る問合せで null の有無を求め、証明できなければ両方の経路をそのまま合流する規則
    /// 書込みを位置で追えない対象の変数では null の有無を証明せず、両方の経路をそのまま合流する規則
    /// </remarks>
    private FlowState Select(
        IOperation existing,
        IOperation replacement,
        IAssignmentOperation? assignment,
        FlowState skipped
    )
    {
        var reference = ValueNullness.Unconverted(existing);
        var variable = LocalVariableOf(reference);
        var isTarget =
            variable is not null && SymbolEqualityComparer.Default.Equals(variable, target);
        var nullness = isTarget
            ? NullnessOfTarget(skipped)
            : NullnessOfOther(variable, reference, replacement);
        var evaluated =
            nullness == NullState.Present && !replacement.Syntax.Span.Contains(beforePosition)
                ? skipped
                : AnalyzeOperation(replacement, skipped);
        var replaced = assignment is null ? evaluated : Write(assignment, evaluated);
        return assignment is not null && isTarget && IsTracked()
            ? ReachingLocalValueTransfer.Coalesce(nullness, skipped, replaced)
            : ReachingLocalValueTransfer.CoalesceOther(nullness, skipped, replaced);
    }

    /// <summary>対象の変数が左辺か代入先として直前に null か null でないかの判定</summary>
    /// <param name="skipped">左辺の評価後で右辺の評価前の状態</param>
    /// <returns>全ての書込みを位置で追えて、到達する定義値と開始時の値から証明できる場合だけその状態で、他は決められない状態</returns>
    private NullState NullnessOfTarget(FlowState skipped) =>
        IsTracked() ? ValueNullness.Of(skipped.Values, skipped.Incoming) : NullState.Unknown;

    /// <summary>対象でない変数が左辺か代入先として直前に null か null でないかの判定</summary>
    /// <param name="variable">左辺か代入先が指すローカル変数か引数で、他の式なら null</param>
    /// <param name="reference">null の有無を変えない変換を外した左辺か代入先</param>
    /// <param name="replacement">左辺が null のときだけ評価される右辺</param>
    /// <returns>右辺が解析する状態か移譲に影響しない場合は問合せず、影響する場合は変数が分かれば問合せの答えで、他は決められない状態</returns>
    private NullState NullnessOfOther(
        ISymbol? variable,
        IOperation reference,
        IOperation replacement
    )
    {
        if (variable is null || _root is null || !AffectsFlow(replacement))
            return NullState.Unknown;

        _oracle ??= new ReachingNullOracle(_root);
        return _oracle.StateAt(variable, reference.Syntax.SpanStart);
    }

    /// <summary>式が指すローカル変数か引数</summary>
    /// <param name="reference">null の有無を変えない変換を外した式</param>
    /// <returns>ローカル変数か引数の参照ならその変数で、他は null</returns>
    private static ISymbol? LocalVariableOf(IOperation reference) =>
        reference switch
        {
            ILocalReferenceOperation local => local.Local,
            IParameterReferenceOperation parameter => parameter.Parameter,
            _ => null,
        };

    /// <summary>評価すると状態か例外などの移譲に影響し得る operation の判定</summary>
    /// <param name="operation">評価する operation</param>
    /// <returns>作成時に実行しない関数本体を除いて、書込みか分岐か throw か失敗し得る評価を含む場合に true</returns>
    private bool AffectsFlow(IOperation operation) =>
        !IsSkippedFunction(operation)
        && (
            operation
                is IThrowOperation
                    or IBranchOperation
                    or IReturnOperation
                    or ITryOperation
                    or IAssignmentOperation
                    or IVariableDeclaratorOperation
            || MayThrow(operation)
            || operation.ChildOperations.Any(AffectsFlow)
        );

    /// <summary>分岐先のラベルを含む source operation 列の評価</summary>
    /// <param name="operations">評価する operation 列</param>
    /// <param name="incoming">列の先頭の状態</param>
    /// <returns>列の末尾まで進む状態</returns>
    internal FlowState AnalyzeSequence(ImmutableArray<IOperation> operations, FlowState incoming) =>
        AnalyzeSequence(operations, 0, incoming);

    /// <summary>using 宣言が列の残りを所有する途中位置からの source operation 列の評価</summary>
    /// <param name="operations">評価する operation 列の全体</param>
    /// <param name="start">評価を始める列の位置</param>
    /// <param name="incoming">開始位置の直前の状態</param>
    /// <returns>列の末尾まで進み列の残りを所有する using 宣言の解放を通過した状態</returns>
    internal FlowState AnalyzeSequence(
        ImmutableArray<IOperation> operations,
        int start,
        FlowState incoming
    )
    {
        var state = incoming;
        for (var index = start; index < operations.Length; index++)
        {
            state = AnalyzeOperation(operations[index], state);
            if (operations[index] is not IUsingDeclarationOperation declaration)
                continue;
            var scope = TextSpan.FromBounds(
                declaration.Syntax.SpanStart,
                operations[operations.Length - 1].Syntax.Span.End
            );
            state = Transfers.AnalyzeDisposing(this, scope, operations, index + 1, state);
            Transfers.Throw(state);
            break;
        }
        return state;
    }

    /// <summary>文列の解放 scope を保つ block と式の operand の評価</summary>
    /// <param name="operation">子要素を評価する operation</param>
    /// <param name="incoming">最初の子要素の直前の状態</param>
    /// <returns>全ての子要素の評価後の状態</returns>
    private FlowState AnalyzeChildren(IOperation operation, FlowState incoming)
    {
        if (operation is IBlockOperation block)
            return AnalyzeSequence(block.Operations, incoming);
        var state = incoming;
        foreach (var child in operation.ChildOperations)
            state = AnalyzeOperation(child, state);
        return state;
    }

    /// <summary>現在の観測位置を含まない関数宣言の識別</summary>
    /// <param name="operation">評価する operation</param>
    /// <returns>作成時に実行しない関数本体なら true</returns>
    private bool IsSkippedFunction(IOperation operation) =>
        operation is IAnonymousFunctionOperation or ILocalFunctionOperation
        && !operation.Syntax.Span.Contains(beforePosition);

    /// <summary>例外経路にも operand の評価前と評価後の状態を渡す operation の識別</summary>
    /// <param name="operation">評価する operation</param>
    /// <returns>利用側の呼出しか失敗し得る値の評価なら true</returns>
    private static bool MayThrow(IOperation operation) =>
        operation
            is IInvocationOperation
                or IObjectCreationOperation
                or IPropertyReferenceOperation
                or IArrayElementReferenceOperation
                or IAwaitOperation
                or IConversionOperation
                or IBinaryOperation
                or IForEachLoopOperation;
}
