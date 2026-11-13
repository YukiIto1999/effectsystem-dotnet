using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>単位の本体からの Deadline 由来の遅延の流れの抽出</summary>
/// <param name="model">要約と member の由来を保持する model</param>
/// <param name="unit">走査する単位</param>
/// <param name="findings">要約だけを求める走査では <c>null</c> となる診断箇所の受け取り</param>
internal sealed class DeadlineUnitWalker(DeadlineFlowModel model, DeadlineUnit unit, IDeadlineFindings? findings)
{
    /// <summary>式の値の由来の評価器</summary>
    private readonly FlowValueEvaluator _evaluator = new(model, unit);

    /// <summary>呼出し先の流れの検索</summary>
    private readonly CalleeCatalog _callees = new(model);

    /// <summary>field と property へ書き込んだ値の由来</summary>
    private readonly Dictionary<ISymbol, FlowValue> _memberWrites = new(SymbolEqualityComparer.Default);

    /// <summary>戻り値の由来</summary>
    private FlowValue _returns = FlowValue.None;

    /// <summary>timeout の生成へ流れた値の引数への依存</summary>
    private FlowValue _sink = FlowValue.None;

    /// <summary>下流へ渡す別の Deadline の生成へ流れた値の引数への依存</summary>
    private FlowValue _replacement = FlowValue.None;

    /// <summary>単位の本体の走査</summary>
    /// <returns>走査で求めた単位の要約</returns>
    internal UnitSummary Walk()
    {
        foreach (var operation in unit.Operations())
            Visit(operation);

        return new UnitSummary(unit.OwnParameters, _returns, _sink, _replacement, _memberWrites);
    }

    /// <summary>operation の種類に応じた流れの記録</summary>
    /// <param name="operation">走査中の operation</param>
    private void Visit(IOperation operation)
    {
        switch (operation)
        {
            case IInvocationOperation invocation:
                HandleCall(invocation, invocation.TargetMethod, CallArgument.From(invocation.Arguments));
                break;
            case IObjectCreationOperation { Constructor: { } constructor } creation:
                HandleCall(creation, constructor, CallArgument.From(creation.Arguments));
                break;
            case IBinaryOperation binary:
                HandleOperator(binary, binary.OperatorMethod);
                break;
            case IUnaryOperation unary:
                HandleOperator(unary, unary.OperatorMethod);
                break;
            case IConversionOperation conversion:
                HandleOperator(conversion, conversion.OperatorMethod);
                break;
            case IReturnOperation returned
                when ReferenceEquals(DeadlineOperationFacts.EnclosingFunction(returned), unit.Function):
                _returns = _returns.Join(_evaluator.Evaluate(returned.ReturnedValue));
                break;
            case ISimpleAssignmentOperation assignment:
                NoteWrite(assignment.Target, assignment.Value);
                break;
            case ICompoundAssignmentOperation compound:
                NoteWrite(compound.Target, compound.Value);
                HandleOperator(compound, compound.OperatorMethod);
                break;
            case IFieldInitializerOperation fieldInitializer:
                foreach (var field in fieldInitializer.InitializedFields)
                    NoteMember(field, _evaluator.Evaluate(fieldInitializer.Value));
                break;
            case IPropertyInitializerOperation propertyInitializer:
                foreach (var property in propertyInitializer.InitializedProperties)
                    NoteMember(property, _evaluator.Evaluate(propertyInitializer.Value));
                break;
        }
    }

    /// <summary>演算子と変換の method の呼出しとしての記録</summary>
    /// <param name="operation">演算子か変換の operation</param>
    /// <param name="method">組み込みなら <c>null</c> となる operation が呼ぶ演算子の method</param>
    private void HandleOperator(IOperation operation, IMethodSymbol? method)
    {
        if (method is not null && method.MethodKind != MethodKind.BuiltinOperator)
            HandleCall(operation, method, CallArgument.Operands(operation, method));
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
            NoteMember(member, _evaluator.Evaluate(value));
    }

    /// <summary>member へ書き込む値の由来の単位と model への記録</summary>
    /// <param name="member">書き込まれる field か property</param>
    /// <param name="value">書き込む値の由来</param>
    private void NoteMember(ISymbol member, FlowValue value)
    {
        var key = member.OriginalDefinition;
        _memberWrites[key] = _memberWrites.TryGetValue(key, out var existing) ? existing.Join(value) : value;
        model.NoteMemberWrite(key, value);
    }

    /// <summary>呼出しが渡す Deadline と遅延の流れの記録と通知</summary>
    /// <param name="call">呼出しか構築か演算子の operation</param>
    /// <param name="target">呼び出す method か constructor か演算子</param>
    /// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
    private void HandleCall(IOperation call, IMethodSymbol target, ImmutableArray<CallArgument> arguments)
    {
        CheckDeadlineArguments(arguments);
        if (target.MethodKind == MethodKind.Constructor)
            NoteConstructorDelegates(arguments);

        var timeout = FlowValue.None;
        var replaced = false;
        foreach (var callee in _callees.Callees(call, target))
        {
            ApplyMemberWrites(callee, arguments);
            var sunk = AbsorbSink(callee, arguments);
            timeout = sunk.Derived ? timeout.Join(sunk) : timeout;
            replaced |= AbsorbReplacement(call, callee, arguments);
        }

        if (findings is null)
            return;

        if (timeout.Derived)
            findings.TimeoutSink(unit, call, timeout);

        if (replaced)
            findings.Replacement(unit, call);
    }

    /// <summary>呼出し先の要約の値を実引数の由来で置き換えた値</summary>
    /// <param name="callee">呼出し先の流れ</param>
    /// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
    /// <param name="value">呼出し先の引数への依存を含む要約の値</param>
    /// <returns>実引数の由来と delegate 引数の呼出し結果を取り込んだ値</returns>
    private FlowValue Flow(CalleeFlow callee, ImmutableArray<CallArgument> arguments, FlowValue value) =>
        _evaluator.ThroughFrames(
            _evaluator.Substitute(callee.Summary, callee.Method, arguments, value),
            callee.Frame);

    /// <summary>呼出し先の timeout の生成へ流れる値の記録</summary>
    /// <param name="callee">呼出し先の流れ</param>
    /// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
    /// <returns>timeout の生成へ渡る値の由来</returns>
    private FlowValue AbsorbSink(CalleeFlow callee, ImmutableArray<CallArgument> arguments)
    {
        var sunk = Flow(callee, arguments, callee.Summary.Sink);
        _sink = _sink.Join(sunk.DependenciesOnly());
        return sunk;
    }

    /// <summary>呼出し先の別の Deadline の生成へ流れる値の記録</summary>
    /// <param name="call">呼出しか構築か演算子の operation</param>
    /// <param name="callee">呼出し先の流れ</param>
    /// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
    /// <returns>受け取った Deadline を別の Deadline へ置き換える流れなら true</returns>
    private bool AbsorbReplacement(IOperation call, CalleeFlow callee, ImmutableArray<CallArgument> arguments)
    {
        var rebuilt = Flow(callee, arguments, callee.Summary.Replacement);
        _replacement = _replacement.Join(rebuilt.DependenciesOnly());
        return rebuilt.Derived ||
            (rebuilt.Inexact && DeadlineOperationFacts.HasIncomingDeadline(call, unit, model.Symbols));
    }

    /// <summary>呼出し先が書き込む field と property への由来の記録</summary>
    /// <param name="callee">呼出し先の流れ</param>
    /// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
    private void ApplyMemberWrites(CalleeFlow callee, ImmutableArray<CallArgument> arguments)
    {
        foreach (var write in callee.Summary.MemberWrites)
        {
            NoteMember(write.Key, Flow(callee, arguments, write.Value));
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
        ImmutableArray<CallArgument> arguments)
    {
        if (!DeadlineOperationFacts.IsDelegateMember(member))
            return;

        var stored = arguments.Where(argument =>
            DeadlineOperationFacts.ParameterOf(argument, callee.Method) is { Type.TypeKind: TypeKind.Delegate } parameter &&
            written.Depends.Contains(parameter));
        foreach (var argument in stored)
            model.NoteDelegateDefinition(member, argument.Value);
    }

    /// <summary>primary constructor の delegate 引数に渡された実引数の定義値としての記録</summary>
    /// <param name="arguments">構築の実引数</param>
    private void NoteConstructorDelegates(ImmutableArray<CallArgument> arguments)
    {
        var captured = arguments
            .Where(argument =>
                argument.Parameter is { Type.TypeKind: TypeKind.Delegate } parameter &&
                DeadlineOperationFacts.IsPrimaryParameter(parameter))
            .Select(argument => (Parameter: argument.Parameter!, argument.Value));
        foreach (var (parameter, value) in captured)
        {
            model.NoteDelegateDefinition(parameter, value);
            if (DeadlineOperationFacts.PositionalPropertyOf(parameter) is { } property)
                model.NoteDelegateDefinition(property, value);
        }
    }

    /// <summary>下流へ渡す Deadline 型の引数が受け取った Deadline そのものかの検査</summary>
    /// <param name="arguments">呼出しの実引数か演算子の被演算子</param>
    private void CheckDeadlineArguments(ImmutableArray<CallArgument> arguments)
    {
        var replaced = arguments
            .Where(argument => model.Symbols.IsDeadline(argument.Parameter?.Type))
            .Select(argument => (Argument: argument, Value: _evaluator.Evaluate(argument.Value)))
            .Where(pair => !pair.Value.PreservesIdentity)
            .ToList();
        foreach (var pair in replaced)
        {
            _replacement = _replacement.Join(pair.Value.DependenciesOnly());
            if (findings is not null && DeadlineOperationFacts.HasIncomingDeadline(pair.Argument.Value, unit, model.Symbols))
                findings.Replacement(unit, pair.Argument.Value);
        }
    }
}
