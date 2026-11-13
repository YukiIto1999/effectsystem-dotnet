using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>単位の本体を走査した Deadline 由来の遅延の流れの要約と、見つけた timeout と置換の通知</summary>
/// <param name="model">要約と member の由来を保持する model</param>
/// <param name="unit">走査する単位</param>
/// <param name="findings">見つけた箇所の受け取り。要約だけを求める走査では <c>null</c></param>
internal sealed class DeadlineUnitWalker(DeadlineFlowModel model, DeadlineUnit unit, IDeadlineFindings? findings)
{
    /// <summary>式の値の由来の評価器</summary>
    private readonly DeadlineTaintEvaluator _evaluator = new(model, unit);

    /// <summary>delegate の呼出し先の解決器</summary>
    private readonly DelegateTargetResolver _delegates = new(model);

    /// <summary>戻り値の由来</summary>
    private DeadlineTaint _returns;

    /// <summary>timeout の生成へ流れた引数の bit 集合</summary>
    private ulong _sinkParameters;

    /// <summary>下流へ渡す別の Deadline の生成へ流れた引数の bit 集合</summary>
    private ulong _replacementParameters;

    /// <summary>単位の本体の走査</summary>
    /// <returns>走査で求めた単位の要約</returns>
    internal UnitSummary Walk()
    {
        foreach (var operation in unit.Operations())
            Visit(operation);

        return new UnitSummary(_returns.Intrinsic, _returns.Parameters, _sinkParameters, _replacementParameters);
    }

    /// <summary>operation の種類に応じた流れの記録</summary>
    /// <param name="operation">走査中の operation</param>
    private void Visit(IOperation operation)
    {
        switch (operation)
        {
            case IInvocationOperation invocation:
                HandleCall(invocation, invocation.TargetMethod, invocation.Arguments);
                break;
            case IObjectCreationOperation { Constructor: { } constructor } creation:
                HandleCall(creation, constructor, creation.Arguments);
                break;
            case IReturnOperation returned
                when ReferenceEquals(DeadlineOperationFacts.EnclosingFunction(returned), unit.Function):
                _returns = _returns.Union(_evaluator.Evaluate(returned.ReturnedValue));
                break;
            case ISimpleAssignmentOperation assignment:
                NoteWrite(assignment.Target, assignment.Value);
                break;
            case ICompoundAssignmentOperation compound:
                NoteWrite(compound.Target, compound.Value);
                break;
            case IFieldInitializerOperation fieldInitializer:
                foreach (var field in fieldInitializer.InitializedFields)
                    model.NoteMemberWrite(field, _evaluator.Evaluate(fieldInitializer.Value));
                break;
            case IPropertyInitializerOperation propertyInitializer:
                foreach (var property in propertyInitializer.InitializedProperties)
                    model.NoteMemberWrite(property, _evaluator.Evaluate(propertyInitializer.Value));
                break;
        }
    }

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
            model.NoteMemberWrite(member, _evaluator.Evaluate(value));
    }

    /// <summary>呼出しが渡す Deadline と遅延の流れの記録と通知</summary>
    /// <param name="call">呼出しか構築の operation</param>
    /// <param name="target">呼び出す method か constructor</param>
    /// <param name="arguments">呼出しの実引数</param>
    private void HandleCall(IOperation call, IMethodSymbol target, ImmutableArray<IArgumentOperation> arguments)
    {
        CheckDeadlineArguments(arguments);
        var timeout = false;
        var replacement = false;
        foreach (var callee in CalleeSummaries(call, target))
            ApplyCallee(callee, arguments, ref timeout, ref replacement);

        if (findings is null)
            return;

        if (timeout)
            findings.TimeoutSink(unit, call);
        if (replacement)
            findings.Replacement(unit, call);
    }

    /// <summary>呼出し先の要約を実引数へ適用した遅延と置換の流れの記録</summary>
    /// <param name="callee">呼出し先の要約</param>
    /// <param name="arguments">呼出しの実引数</param>
    /// <param name="timeout">遅延が timeout の生成へ渡った場合に true へ更新する旗</param>
    /// <param name="replacement">遅延が別の Deadline の生成へ渡った場合に true へ更新する旗</param>
    private void ApplyCallee(
        UnitSummary callee,
        ImmutableArray<IArgumentOperation> arguments,
        ref bool timeout,
        ref bool replacement)
    {
        foreach (var argument in arguments)
        {
            var ordinal = argument.Parameter?.Ordinal ?? -1;
            if (DeadlineTaint.Contains(callee.SinkParameters, ordinal))
                timeout |= Absorb(argument, ref _sinkParameters);
            if (DeadlineTaint.Contains(callee.ReplacementParameters, ordinal))
                replacement |= Absorb(argument, ref _replacementParameters);
        }
    }

    /// <summary>実引数の由来の評価と、依存する引数の集合への合流</summary>
    /// <param name="argument">評価する実引数</param>
    /// <param name="mask">依存する引数の集合の更新先</param>
    /// <returns>実引数が Deadline から直接導かれていれば true</returns>
    private bool Absorb(IArgumentOperation argument, ref ulong mask)
    {
        var taint = _evaluator.Evaluate(argument.Value);
        mask |= taint.Parameters;
        return taint.Intrinsic;
    }

    /// <summary>下流へ渡す Deadline 型の引数が受け取った Deadline そのものかの検査</summary>
    /// <param name="arguments">呼出しの実引数</param>
    private void CheckDeadlineArguments(ImmutableArray<IArgumentOperation> arguments)
    {
        foreach (var argument in arguments)
        {
            if (!model.Symbols.IsDeadline(argument.Parameter?.Type) ||
                DeadlineIdentityFacts.PreservesIncoming(argument.Value, model.Symbols))
            {
                continue;
            }

            _replacementParameters |= _evaluator.Evaluate(argument.Value).Parameters;
            if (findings is not null && DeadlineOperationFacts.HasIncomingDeadline(argument, unit, model.Symbols))
                findings.Replacement(unit, argument.Value);
        }
    }

    /// <summary>呼出し先として遅延か置換の流れを持つ要約の列挙</summary>
    /// <param name="call">呼出しか構築の operation</param>
    /// <param name="target">呼び出す method か constructor</param>
    /// <returns>framework の timeout 生成面と、source で追跡できる呼出し先の要約</returns>
    private IEnumerable<UnitSummary> CalleeSummaries(IOperation call, IMethodSymbol target)
    {
        if (target.MethodKind != MethodKind.DelegateInvoke)
        {
            foreach (var summary in SummariesOf(target))
                yield return summary;

            yield break;
        }

        foreach (var method in _delegates.Resolve((call as IInvocationOperation)?.Instance).Methods)
        {
            foreach (var summary in SummariesOf(method))
                yield return summary;
        }
    }

    /// <summary>method の呼出しが持つ遅延か置換の流れの要約</summary>
    /// <param name="method">呼び出す method か constructor</param>
    /// <returns>framework の timeout 生成面の要約と、source の本体の要約</returns>
    private IEnumerable<UnitSummary> SummariesOf(IMethodSymbol method)
    {
        var sinks = TimeoutSinkCatalog.DurationParameters(method);
        if (sinks != 0UL)
            yield return new UnitSummary(false, 0UL, sinks, 0UL);

        if (model.TryGetUnit(method, out var callee))
            yield return model.SummaryOf(callee.Symbol);
    }
}
