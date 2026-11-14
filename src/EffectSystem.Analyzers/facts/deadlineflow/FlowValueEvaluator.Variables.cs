using System.Linq;
using EffectSystem.Analyzers.Facts.LocalValueFlow;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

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
    private FlowValue ValueOf(
        ISymbol variable,
        IParameterSymbol? parameter,
        ITypeSymbol? type,
        IOperation reference
    )
    {
        var root = DeadlineOperationFacts.Topmost(reference);
        var writes = VariableWriteIndex.Of(root, variable);
        var initial = parameter is null
            ? FlowValue.None
            : FlowValue.OfParameter(parameter, Model.Symbols.ShapeOf(type));
        if (writes.Items.Count == 0)
            return parameter is null ? Unknown(type) : initial;

        return writes.IsFlowInsensitiveAt(reference)
            ? writes.Items.Aggregate(
                initial,
                (value, write) =>
                    value.Join(write.Value is null ? Unknown(type) : Evaluate(write.Value))
            )
            : JoinReaching(variable, type, root, reference.Syntax.SpanStart, initial);
    }

    /// <summary>参照の位置へ到達する定義の由来の合流</summary>
    /// <param name="variable">参照されるローカル変数か引数</param>
    /// <param name="type">変数の型</param>
    /// <param name="root">変数を含む本体の起点</param>
    /// <param name="position">参照の構文位置</param>
    /// <param name="initial">引数の呼出し時の値の由来</param>
    /// <returns>何も届かなければ出所不明の値となる到達する定義と残る呼出し時の値の由来の合流で、null でないと確かめられた定義は欠如を除いた由来</returns>
    private FlowValue JoinReaching(
        ISymbol variable,
        ITypeSymbol? type,
        IOperation root,
        int position,
        FlowValue initial
    )
    {
        var reaching = ReachingDefinitions.BeforeOwnAssignment(variable, root, position);
        if (reaching.Values.Count == 0 && !reaching.IncomingReaches)
            return Unknown(type);

        var joined = FlowValue.None;
        if (reaching.IncomingReaches)
            joined = reaching.IncomingPresent ? initial.WithoutAbsent() : initial;
        foreach (var definition in reaching.Values)
        {
            var evaluated = Evaluate(definition.Value);
            joined = joined.Join(definition.Present ? evaluated.WithoutAbsent() : evaluated);
        }

        return joined;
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
