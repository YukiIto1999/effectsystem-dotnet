using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>保存された値の由来と delegate 定義の記録</summary>
internal sealed partial class DeadlineUnitWalker
{
    /// <summary>field か property への書込みの由来の記録</summary>
    /// <param name="target">代入先</param>
    /// <param name="value">代入する値</param>
    private void NoteWrite(IOperation target, IOperation value)
    {
        var member = OperationTraversalFacts.UnwrapConversionsAndParentheses(target) switch
        {
            IFieldReferenceOperation field => (ISymbol)field.Field,
            IPropertyReferenceOperation property => property.Property,
            _ => null,
        };
        if (member is not null)
            NoteMember(member, _evaluator.Evaluate(value));
    }

    /// <summary>member へ書き込む値の由来の単位と model への記録</summary>
    /// <param name="member">書き込まれる field か property</param>
    /// <param name="value">書き込む値の由来</param>
    private void NoteMember(ISymbol member, FlowValue value)
    {
        var key = member.OriginalDefinition;
        _memberWrites[key] = _memberWrites.TryGetValue(key, out var existing)
            ? existing.Join(value)
            : value;
        model.NoteMemberWrite(key, value.Closed());
    }

    /// <summary>呼出し先が書き込む field と property への由来の記録</summary>
    /// <param name="call">呼出しか構築か演算子の operation</param>
    /// <param name="callee">呼出し先の流れ</param>
    /// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
    private void ApplyMemberWrites(
        IOperation call,
        CalleeFlow callee,
        ImmutableArray<CallArgument> arguments
    )
    {
        foreach (var write in callee.Summary.MemberWrites)
        {
            NoteMember(write.Key, Flow(call, callee, arguments, write.Value));
            NoteStoredDelegates(write.Key, write.Value, callee, arguments);
        }
    }

    /// <summary>呼出し先が member へ保存した delegate 引数の実引数の定義値としての記録</summary>
    /// <param name="member">書き込まれる field か property</param>
    /// <param name="written">呼出し先が書き込む値の引数への依存</param>
    /// <param name="callee">呼出し先の流れ</param>
    /// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
    private void NoteStoredDelegates(
        ISymbol member,
        FlowValue written,
        CalleeFlow callee,
        ImmutableArray<CallArgument> arguments
    )
    {
        if (!DeadlineOperationFacts.IsDelegateMember(member))
            return;

        var stored = arguments.Where(argument =>
            DeadlineOperationFacts.ParameterOf(argument, callee.Method)
                is { Type.TypeKind: TypeKind.Delegate } parameter
            && written.ReferencedParameters.Contains(parameter)
        );
        foreach (var argument in stored)
            model.NoteDelegateDefinition(member, argument.Value);
    }

    /// <summary>primary constructor の delegate 引数に渡された実引数の定義値としての記録</summary>
    /// <param name="arguments">構築の実引数</param>
    private void NoteConstructorDelegates(ImmutableArray<CallArgument> arguments)
    {
        var captured = arguments
            .Where(argument =>
                argument.Parameter is { Type.TypeKind: TypeKind.Delegate } parameter
                && DeadlineOperationFacts.IsPrimaryParameter(parameter)
            )
            .Select(argument => (Parameter: argument.Parameter!, argument.Value));
        foreach (var (parameter, value) in captured)
        {
            model.NoteDelegateDefinition(parameter, value);
            if (DeadlineOperationFacts.PositionalPropertyOf(parameter) is { } property)
                model.NoteDelegateDefinition(property, value);
        }
    }
}
