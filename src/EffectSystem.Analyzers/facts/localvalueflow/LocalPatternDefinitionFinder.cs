using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>指定位置より前にあるパターン変数の直近定義の探索器</summary>
/// <param name="target">探索対象のローカル変数</param>
/// <param name="beforePosition">探索範囲の終端となる構文位置</param>
internal sealed class LocalPatternDefinitionFinder(
    ILocalSymbol target,
    int beforePosition) : OperationWalker
{
    /// <summary>採用済み pattern 定義の最大構文位置</summary>
    private int _position = -1;

    /// <summary>対象ローカルを最後に宣言した pattern operation</summary>
    internal IIsPatternOperation? Match { get; private set; }

    /// <summary>探索範囲内の最新 pattern 宣言を確定する走査</summary>
    /// <param name="operation">走査中の is pattern</param>
    public override void VisitIsPattern(IIsPatternOperation operation)
    {
        if (operation.Syntax.SpanStart < beforePosition &&
            operation.Syntax.SpanStart > _position &&
            operation.Pattern is
                IDeclarationPatternOperation declaration &&
            SymbolEqualityComparer.Default.Equals(
                declaration.DeclaredSymbol,
                target))
        {
            _position = operation.Syntax.SpanStart;
            Match = operation;
        }

        base.VisitIsPattern(operation);
    }
}
