using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics.CapturedRequirementBypass;

/// <summary>指定位置より前にあるローカル変数の直近定義の探索器</summary>
/// <param name="target">探索対象のローカル変数</param>
/// <param name="beforePosition">探索範囲の終端となる構文位置</param>
internal sealed class LocalDefinitionFinder(
    ILocalSymbol target,
    int beforePosition) : OperationWalker
{
    /// <summary>採用済み定義の最大構文位置</summary>
    private int _position = -1;

    /// <summary>探索範囲内で最後に代入された値</summary>
    internal IOperation? Value { get; private set; }

    /// <summary>宣言 initializer を定義候補に加える走査</summary>
    /// <param name="operation">走査中の変数宣言</param>
    public override void VisitVariableDeclarator(
        IVariableDeclaratorOperation operation)
    {
        if (SymbolEqualityComparer.Default.Equals(
                operation.Symbol,
                target) &&
            operation.Initializer?.Value is { } value)
        {
            Consider(value, operation.Syntax.SpanStart);
        }
        base.VisitVariableDeclarator(operation);
    }

    /// <summary>単純代入の右辺を定義候補に加える走査</summary>
    /// <param name="operation">走査中の単純代入</param>
    public override void VisitSimpleAssignment(
        ISimpleAssignmentOperation operation)
    {
        IOperation assignmentTarget = operation.Target;
        while (assignmentTarget is IConversionOperation conversion)
            assignmentTarget = conversion.Operand;
        if (assignmentTarget is ILocalReferenceOperation local &&
            SymbolEqualityComparer.Default.Equals(local.Local, target))
        {
            Consider(operation.Value, operation.Syntax.SpanStart);
        }

        base.VisitSimpleAssignment(operation);
    }

    /// <summary>構文位置が新しい候補による定義値更新</summary>
    /// <param name="value">候補となる定義値</param>
    /// <param name="position">候補の構文位置</param>
    private void Consider(IOperation value, int position)
    {
        if (position >= beforePosition || position <= _position)
            return;

        _position = position;
        Value = value;
    }
}
