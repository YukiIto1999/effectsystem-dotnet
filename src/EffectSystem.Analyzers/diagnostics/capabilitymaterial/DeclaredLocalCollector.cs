using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics.CapabilityMaterial;

/// <summary>declaration expression 内の local 収集器</summary>
internal sealed class DeclaredLocalCollector : OperationWalker
{
    /// <summary>収集済み local の一覧</summary>
    internal List<ILocalSymbol> Locals { get; } = [];

    /// <summary>variable declarator の走査</summary>
    /// <param name="operation">走査する variable declarator</param>
    public override void VisitVariableDeclarator(
        IVariableDeclaratorOperation operation)
    {
        Add(operation.Symbol);
        base.VisitVariableDeclarator(operation);
    }

    /// <summary>local reference の走査</summary>
    /// <param name="operation">走査する local reference</param>
    public override void VisitLocalReference(ILocalReferenceOperation operation)
    {
        if (operation.IsDeclaration)
            Add(operation.Local);
        base.VisitLocalReference(operation);
    }

    /// <summary>local の重複なし追加</summary>
    /// <param name="local">追加する local symbol</param>
    private void Add(ILocalSymbol local)
    {
        if (!Locals.Any(
                candidate =>
                    SymbolEqualityComparer.Default.Equals(candidate, local)))
        {
            Locals.Add(local);
        }
    }
}
