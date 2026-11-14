using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>到達状態の更新と制御移譲を生む operation の識別</summary>
internal static class ReachingOperationFacts
{
    /// <summary>評価すると状態か例外などの移譲に影響し得る operation の判定</summary>
    /// <param name="operation">評価する operation</param>
    /// <param name="beforePosition">実行対象の関数本体を区別する状態の観測位置</param>
    /// <returns>作成時に実行しない関数本体を除いて書込みか分岐か throw か失敗し得る評価を含む場合に true</returns>
    internal static bool AffectsFlow(IOperation operation, int beforePosition)
    {
        if (IsSkippedFunction(operation, beforePosition))
            return false;

        if (
            operation
                is IThrowOperation
                    or IBranchOperation
                    or IReturnOperation
                    or ITryOperation
                    or IAssignmentOperation
                    or IVariableDeclaratorOperation
            || MayThrow(operation)
        )
            return true;

        var children = operation.ChildOperations.GetEnumerator();
        while (children.MoveNext())
        {
            if (AffectsFlow(children.Current, beforePosition))
                return true;
        }

        return false;
    }

    /// <summary>現在の観測位置を含まない関数宣言の識別</summary>
    /// <param name="operation">評価する operation</param>
    /// <param name="beforePosition">実行対象の関数本体を区別する状態の観測位置</param>
    /// <returns>作成時に実行しない関数本体なら true</returns>
    internal static bool IsSkippedFunction(IOperation operation, int beforePosition) =>
        operation is IAnonymousFunctionOperation or ILocalFunctionOperation
        && !operation.Syntax.Span.Contains(beforePosition);

    /// <summary>例外経路にも operand の評価前と評価後の状態を渡す operation の識別</summary>
    /// <param name="operation">評価する operation</param>
    /// <returns>利用側の呼出しか失敗し得る値の評価なら true</returns>
    internal static bool MayThrow(IOperation operation) =>
        operation
            is IInvocationOperation
                or IObjectCreationOperation
                or IPropertyReferenceOperation
                or IArrayElementReferenceOperation
                or IAwaitOperation
                or IConversionOperation
                or IBinaryOperation
                or IForEachLoopOperation;
}
