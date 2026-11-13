using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using EffectSystem.Analyzers.Facts.LocalValueFlow;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>ローカル変数と引数の値を到達する定義と本体の全ての書込みから決める評価</summary>
internal sealed partial class FlowValueEvaluator
{
    /// <summary>ローカル変数か引数の参照の値の由来の評価</summary>
    /// <param name="variable">参照されるローカル変数か引数</param>
    /// <param name="reference">変数の参照</param>
    /// <returns>呼出し元から見えない引数なら出所不明の値となる参照の位置へ到達する定義の由来</returns>
    private FlowValue EvaluateVariable(ISymbol variable, IOperation reference)
    {
        var parameter = variable as IParameterSymbol;
        var type = parameter?.Type ?? (variable as ILocalSymbol)?.Type;
        if (parameter is not null && !IsVisible(parameter, reference))
            return Unknown(type);

        var position = reference.Syntax.SpanStart;
        if (!_guard.Enter(variable, position))
            return FlowValue.None;

        try
        {
            return ValueOf(variable, parameter, type, reference);
        }
        finally
        {
            _guard.Exit(variable, position);
        }
    }

    /// <summary>参照の位置での変数の値の由来</summary>
    /// <param name="variable">参照されるローカル変数か引数</param>
    /// <param name="parameter">変数が引数ならその引数</param>
    /// <param name="type">変数の型</param>
    /// <param name="reference">変数の参照</param>
    /// <returns>到達する定義か本体の全ての書込みを合流した由来</returns>
    private FlowValue ValueOf(ISymbol variable, IParameterSymbol? parameter, ITypeSymbol? type, IOperation reference)
    {
        var root = DeadlineOperationFacts.Topmost(reference);
        var writes = Model.Writes.Of(root, variable);
        var initial = parameter is null ? FlowValue.None : FlowValue.OfParameter(parameter, Model.Symbols.ShapeOf(type));
        if (writes.Items.Count == 0)
            return parameter is null ? Unknown(type) : initial;

        return IsFlowInsensitive(writes, reference)
            ? writes.Items.Aggregate(
                initial,
                (value, write) => value.Join(write.Value is null ? Unknown(type) : Evaluate(write.Value)))
            : JoinReaching(variable, type, root, reference.Syntax.SpanStart, initial);
    }

    /// <summary>到達する定義だけでは参照の値を決められない変数かの判定</summary>
    /// <param name="writes">変数への本体の全ての書込み</param>
    /// <param name="reference">変数の参照</param>
    /// <returns>位置を追えない書込み・入れ子の関数からの書込み・関数をまたぐ参照・ループをまたぐ書込みのいずれかがある場合に true</returns>
    private static bool IsFlowInsensitive(VariableWrites writes, IOperation reference) =>
        writes.HasUntrackedWrite ||
        writes.HasWriteOutsideDeclaringFunction ||
        !ReferenceEquals(DeadlineOperationFacts.EnclosingFunction(reference), writes.DeclaringFunction) ||
        IsLoopCarried(writes, reference);

    /// <summary>参照を含むループの中で書き込まれ前の反復の値が届き得る判定</summary>
    /// <param name="writes">変数への本体の全ての書込み</param>
    /// <param name="reference">変数の参照</param>
    /// <returns>参照を含むループの中に書込みがある場合に true</returns>
    private static bool IsLoopCarried(VariableWrites writes, IOperation reference)
    {
        for (var current = reference.Parent;
            current is not null && !ReferenceEquals(current, writes.DeclaringFunction);
            current = current.Parent)
        {
            if (current is ILoopOperation loop &&
                writes.Items.Any(write => loop.Syntax.Span.Contains(write.Site.Syntax.Span)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>参照の位置へ到達する定義の由来の合流</summary>
    /// <param name="variable">参照されるローカル変数か引数</param>
    /// <param name="type">変数の型</param>
    /// <param name="root">変数を含む本体の起点</param>
    /// <param name="position">参照の構文位置</param>
    /// <param name="initial">引数の呼出し時の値の由来</param>
    /// <returns>何も届かなければ出所不明の値となる到達する定義と残る呼出し時の値の由来の合流</returns>
    private FlowValue JoinReaching(ISymbol variable, ITypeSymbol? type, IOperation root, int position, FlowValue initial)
    {
        var reaching = BeforeOwnAssignment(variable, root, position);
        if (reaching.Values.Count == 0 && !reaching.IncomingReaches)
            return Unknown(type);

        var start = reaching.IncomingReaches ? initial : FlowValue.None;
        return reaching.Values.Aggregate(start, (value, definition) => value.Join(Evaluate(definition)));
    }

    /// <summary>参照を自分の値に含む代入を除いた参照の位置へ到達する定義</summary>
    /// <param name="variable">参照されるローカル変数か引数</param>
    /// <param name="root">変数を含む本体の起点</param>
    /// <param name="position">参照の構文位置</param>
    /// <returns>参照が属する代入の直前に到達する定義へ置き換えた定義</returns>
    private static ReachingValues BeforeOwnAssignment(ISymbol variable, IOperation root, int position)
    {
        var reaching = LocalValueFlowFacts.ReachingSymbolValues(variable, root, position);
        var own = reaching.Values.Where(value => value.Syntax.Span.Contains(position)).ToList();
        if (own.Count == 0)
            return reaching;

        var before = own
            .Select(value => LocalValueFlowFacts.ReachingSymbolValues(variable, root, AssignmentStart(value)))
            .ToList();
        return new ReachingValues(
            reaching.Values.Except(own).Concat(before.SelectMany(values => values.Values)).ToList(),
            reaching.IncomingReaches || before.Any(values => values.IncomingReaches));
    }

    /// <summary>定義値を持つ代入か宣言の構文位置</summary>
    /// <param name="value">定義の値の operation</param>
    /// <returns>見つからなければ値自身の開始位置となる値を含む代入か宣言の開始位置</returns>
    private static int AssignmentStart(IOperation value)
    {
        for (var current = value.Parent; current is not null; current = current.Parent)
        {
            if (current is ISimpleAssignmentOperation or IVariableDeclaratorOperation)
                return current.Syntax.SpanStart;
        }

        return value.Syntax.SpanStart;
    }

    /// <summary>引数が参照の位置から字句的に見える引数かの判定</summary>
    /// <param name="parameter">参照される引数</param>
    /// <param name="reference">引数の参照</param>
    /// <returns>参照を含む関数か method の引数なら true で型の状態として捕捉された primary constructor の引数なら false</returns>
    private bool IsVisible(IParameterSymbol parameter, IOperation reference)
    {
        var owner = parameter.ContainingSymbol;
        for (var current = reference.Parent; current is not null; current = current.Parent)
        {
            var function = current switch
            {
                IAnonymousFunctionOperation anonymous => anonymous.Symbol,
                ILocalFunctionOperation local => local.Symbol,
                _ => null,
            };
            if (function is not null && SymbolEqualityComparer.Default.Equals(function, owner))
                return true;
        }

        ISymbol? symbol = Unit.Symbol;
        while (symbol is IMethodSymbol method)
        {
            if (SymbolEqualityComparer.Default.Equals(method, owner))
                return true;

            symbol = method.ContainingSymbol;
        }

        return false;
    }
}
