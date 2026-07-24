using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics.CapturedRequirementBypass;

/// <summary>指定したシンボルに対応するローカル関数の探索器</summary>
/// <param name="target">探索対象のメソッドシンボル</param>
internal sealed class LocalFunctionFinder(
    IMethodSymbol target) : OperationWalker
{
    /// <summary>対象シンボルに一致したローカル関数本体</summary>
    internal ILocalFunctionOperation? Match { get; private set; }

    /// <summary>対象シンボルのローカル関数を確定する走査</summary>
    /// <param name="operation">走査中のローカル関数</param>
    public override void VisitLocalFunction(
        ILocalFunctionOperation operation)
    {
        if (SymbolEqualityComparer.Default.Equals(
                operation.Symbol,
                target))
        {
            Match = operation;
        }
        else
        {
            base.VisitLocalFunction(operation);
        }
    }
}
