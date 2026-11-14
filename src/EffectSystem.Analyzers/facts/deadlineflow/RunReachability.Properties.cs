using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>property の読取りと書込みが実際に呼ぶ accessor の到達判定</summary>
internal sealed partial class RunReachability
{
    /// <summary>property の参照が使う全ての accessor が Run へ到達しないことの判定</summary>
    /// <param name="reference">property 参照</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>読取りと書込みに使う accessor を全て証明できた場合に true</returns>
    private bool IsAccessorRunFree(IPropertyReferenceOperation reference, HashSet<ISymbol> visited)
    {
        var access = PropertyAccessOf(reference);
        return (
                !access.Reads
                || reference.Property.GetMethod is not { } getter
                || IsMethodRunFree(getter, visited)
            )
            && (
                !access.Writes
                || reference.Property.SetMethod is not { } setter
                || IsMethodRunFree(setter, visited)
            );
    }

    /// <summary>property の参照が使う読取りと書込みの区別</summary>
    /// <param name="reference">property 参照</param>
    /// <returns>ref の戻り値では getter だけを使う読取りと書込みの有無の組</returns>
    private static (bool Reads, bool Writes) PropertyAccessOf(IPropertyReferenceOperation reference)
    {
        if (reference.Property.ReturnsByRef || reference.Property.ReturnsByRefReadonly)
            return (true, false);

        IOperation target = reference;
        while (target.Parent is IParenthesizedOperation or ITupleOperation)
            target = target.Parent;

        return target.Parent switch
        {
            ISimpleAssignmentOperation assignment when ReferenceEquals(assignment.Target, target) =>
                (false, true),
            IDeconstructionAssignmentOperation assignment
                when ReferenceEquals(assignment.Target, target) => (false, true),
            ICompoundAssignmentOperation assignment
                when ReferenceEquals(assignment.Target, target) => (true, true),
            ICoalesceAssignmentOperation assignment
                when ReferenceEquals(assignment.Target, target) => (true, true),
            IIncrementOrDecrementOperation increment
                when ReferenceEquals(increment.Target, target) => (true, true),
            _ => (true, false),
        };
    }
}
