using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.EffectOperationFacts;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;

namespace EffectSystem.Analyzers.Facts;

/// <summary>Effect callback の引数供給形に関する判定</summary>
internal static class EffectCallbackProvenanceFacts
{
    /// <summary>Effect callback から供給される匿名関数引数の識別</summary>
    internal static bool IsEffectDerivedCallbackParameter(
        IAnonymousFunctionOperation function)
    {
        var invocation = AssociatedInvocation(function);
        if (invocation is null)
            return false;
        if (IsEffectAccessInvocation(invocation))
            return true;

        return invocation.TargetMethod.Name is "Bind" or "SelectMany" &&
            IsEffectType(invocation.Instance?.Type) &&
            !IsNoRequirementsEffect(invocation.Instance?.Type);
    }

    /// <summary>匿名関数が所有する引数シンボルの照合</summary>
    internal static bool ContainsParameter(
        IAnonymousFunctionOperation function,
        IParameterSymbol parameter) =>
        function.Symbol.Parameters.Any(candidate =>
            SymbolEqualityComparer.Default.Equals(
                candidate,
                parameter));
}
