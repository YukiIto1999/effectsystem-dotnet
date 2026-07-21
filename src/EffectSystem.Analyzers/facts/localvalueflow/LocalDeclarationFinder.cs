using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>ローカル変数に対応する宣言の探索器</summary>
/// <param name="target">探索対象のローカル変数</param>
internal sealed class LocalDeclarationFinder(
    ILocalSymbol target) : OperationWalker
{
    /// <summary>対象シンボルに一致した変数宣言</summary>
    internal IVariableDeclaratorOperation? Match { get; private set; }

    /// <summary>対象ローカルの宣言を確定する走査</summary>
    /// <param name="operation">走査中の変数宣言</param>
    public override void VisitVariableDeclarator(
        IVariableDeclaratorOperation operation)
    {
        if (SymbolEqualityComparer.Default.Equals(
                operation.Symbol,
                target))
        {
            Match = operation;
        }
        else
        {
            base.VisitVariableDeclarator(operation);
        }
    }
}
