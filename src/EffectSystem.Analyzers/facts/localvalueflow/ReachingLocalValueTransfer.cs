using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.OperationTraversalFacts;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>ローカル変数と引数への値転送規則</summary>
internal static class ReachingLocalValueTransfer
{
    /// <summary>対象の変数への値転送</summary>
    /// <param name="target">解析対象のローカル変数か引数</param>
    /// <param name="operation">転送候補の operation</param>
    /// <param name="incoming">operation 直前の状態</param>
    /// <param name="result">転送後の状態</param>
    /// <returns>対象の変数への転送なら true</returns>
    internal static bool TryApply(
        ISymbol target,
        IOperation operation,
        FlowState incoming,
        out FlowState result)
    {
        if (operation is IVariableDeclaratorOperation declarator &&
            SymbolEqualityComparer.Default.Equals(
                declarator.Symbol,
                target))
        {
            result = declarator.Initializer?.Value is { } initializer
                ? new FlowState([initializer], incoming.CanContinue)
                : incoming;
            return true;
        }

        if (operation is ISimpleAssignmentOperation assignment &&
            ReferencesTarget(target, assignment.Target))
        {
            result = new FlowState(
                [assignment.Value],
                incoming.CanContinue);
            return true;
        }

        result = incoming;
        return false;
    }

    /// <summary>対象の変数の参照の判定</summary>
    /// <param name="target">解析対象のローカル変数か引数</param>
    /// <param name="operation">参照候補の operation</param>
    /// <returns>対象の変数への参照なら true</returns>
    private static bool ReferencesTarget(
        ISymbol target,
        IOperation operation)
    {
        operation = UnwrapConversionsAndParentheses(operation);

        return operation switch
        {
            ILocalReferenceOperation local =>
                SymbolEqualityComparer.Default.Equals(local.Local, target),
            IParameterReferenceOperation parameter =>
                SymbolEqualityComparer.Default.Equals(parameter.Parameter, target),
            _ => false,
        };
    }
}
