using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.AnalyzerScope;

namespace EffectSystem.Analyzers.Facts;

/// <summary><c>EffectRuntime.Run</c> が所有する期限通知の時計観測と timer 設定の固定された owner の判定</summary>
internal static class DeadlineNotificationOwnerFacts
{
    /// <summary>期限の実行所有者に限定した時刻操作の許可判定</summary>
    /// <param name="symbol">呼出しを直接含む宣言</param>
    /// <param name="invocation">呼び出す時刻操作</param>
    /// <returns>EffectSystem assembly の所有者の固定された method と署名の操作との一致</returns>
    internal static bool IsOwnedInvocation(ISymbol symbol, IInvocationOperation invocation)
    {
        if (
            symbol is not IMethodSymbol owner
            || !IsEffectSystemDefinitionSymbol(owner)
            || owner.Arity != 0
        )
        {
            return false;
        }

        for (var parent = invocation.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is IAnonymousFunctionOperation or ILocalFunctionOperation)
                return false;
        }

        var target = invocation.TargetMethod;
        var ownerType = owner.ContainingType.ToDisplayString();
        var targetType = target.ContainingType.ToDisplayString();
        if (ownerType == "EffectSystem.Domain.Deadline")
        {
            return targetType == "System.TimeProvider"
                && target is { Name: "GetTimestamp", Parameters.Length: 0 }
                && (
                    (
                        owner is { Name: "FromBudget", IsStatic: true, Parameters.Length: 2 }
                        && owner.Parameters[0].Type.ToDisplayString() == "System.TimeProvider"
                        && owner.Parameters[1].Type.ToDisplayString() == "System.TimeSpan"
                        && owner.ReturnType.ToDisplayString() == "EffectSystem.Domain.Deadline"
                    )
                    || (
                        owner is { Name: "Remaining", IsStatic: false, Parameters.Length: 1 }
                        && owner.Parameters[0].Type.ToDisplayString() == "System.TimeProvider"
                        && owner.ReturnType.ToDisplayString() == "System.TimeSpan"
                    )
                );
        }

        if (ownerType != "EffectSystem.Domain.DeadlineCancellation")
            return false;

        return (
                owner is { MethodKind: MethodKind.Constructor, Parameters.Length: 3 }
                && owner.Parameters[0].Type.ToDisplayString() == "EffectSystem.Domain.Deadline"
                && owner.Parameters[1].Type.ToDisplayString() == "System.TimeProvider"
                && owner.Parameters[2].Type.ToDisplayString()
                    == "System.Threading.CancellationToken"
                && targetType == "System.TimeProvider"
                && target.Name == "CreateTimer"
            )
            || (
                owner
                    is {
                        Name: "RearmOnce",
                        IsStatic: false,
                        ReturnsVoid: true,
                        Parameters.Length: 0
                    }
                && targetType == "System.Threading.ITimer"
                && target.Name == "Change"
            );
    }
}
