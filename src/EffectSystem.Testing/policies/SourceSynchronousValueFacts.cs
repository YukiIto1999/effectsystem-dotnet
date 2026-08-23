using Microsoft.CodeAnalysis;
using EffectSystem.Testing.Delegates;

namespace EffectSystem.Testing.Policies;

/// <summary>比較や値変換用 interface が公開する型を同期的に扱えるかの判定</summary>
internal sealed class SourceSynchronousValueFacts(
    SourcePolicyFrameworkCatalog framework,
    INamedTypeSymbol? effectType)
{
    internal bool IsSynchronousValue(
        ITypeSymbol type,
        Func<ITypeSymbol, bool> isCapabilityContract) =>
        IsSynchronousValue(
            type,
            isCapabilityContract,
            new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    private bool IsSynchronousValue(
        ITypeSymbol type,
        Func<ITypeSymbol, bool> isCapabilityContract,
        HashSet<ITypeSymbol> visited)
    {
        if (type.SpecialType == SpecialType.System_Void ||
            type.TypeKind is TypeKind.Dynamic or TypeKind.Pointer or
                TypeKind.FunctionPointer)
        {
            return false;
        }

        if (!visited.Add(type))
            return true;

        if (type is ITypeParameterSymbol parameter)
        {
            return parameter.ConstraintTypes.All(constraint =>
                IsSynchronousValue(
                    constraint,
                    isCapabilityContract,
                    visited));
        }

        if (type is IArrayTypeSymbol array)
        {
            return IsSynchronousValue(
                array.ElementType,
                isCapabilityContract,
                visited);
        }

        if (type is not INamedTypeSymbol named)
            return true;

        var original = named.OriginalDefinition;
        if ((effectType is not null &&
             SymbolEqualityComparer.Default.Equals(original, effectType)) ||
            framework.AsynchronousValues.Contains(original) ||
            IsEffectShapedDelegate(named))
        {
            return false;
        }

        if (named.TypeKind == TypeKind.Delegate &&
            named.DelegateInvokeMethod is { } invoke &&
            (invoke.ReturnsByRef ||
             invoke.ReturnsByRefReadonly ||
             !IsSynchronousValue(
                 invoke.ReturnType,
                 isCapabilityContract,
                 visited) ||
             invoke.Parameters.Any(parameter =>
                 parameter.RefKind != RefKind.None ||
                 !IsSynchronousValue(
                     parameter.Type,
                     isCapabilityContract,
                     visited))))
        {
            return false;
        }

        return IsSynchronousNamedValue(
            named,
            isCapabilityContract,
            visited);
    }

    private bool IsSynchronousNamedValue(
        INamedTypeSymbol named,
        Func<ITypeSymbol, bool> isCapabilityContract,
        HashSet<ITypeSymbol> visited) =>
        (named.TypeKind != TypeKind.Interface ||
         !isCapabilityContract(named)) &&
            named.OriginalDefinition.TypeParameters.All(parameter =>
                IsSynchronousValue(
                    parameter,
                    isCapabilityContract,
                    visited)) &&
            named.TypeArguments.All(argument =>
                IsSynchronousValue(
                    argument,
                    isCapabilityContract,
                    visited)) &&
            HasSynchronousContainingTypeSurface(
                named.ContainingType,
                isCapabilityContract,
                visited);

    private bool HasSynchronousContainingTypeSurface(
        INamedTypeSymbol? type,
        Func<ITypeSymbol, bool> isCapabilityContract,
        HashSet<ITypeSymbol> visited) =>
        type is null ||
        (type.OriginalDefinition.TypeParameters.All(parameter =>
             IsSynchronousValue(
                 parameter,
                 isCapabilityContract,
                 visited)) &&
         type.TypeArguments.All(argument =>
             IsSynchronousValue(
                 argument,
                 isCapabilityContract,
                 visited)) &&
         HasSynchronousContainingTypeSurface(
             type.ContainingType,
             isCapabilityContract,
             visited));

    private static bool IsEffectShapedDelegate(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Delegate &&
        type.DelegateInvokeMethod is { } invoke &&
        (DelegateTypeFacts.ReturnsEffect(invoke.ReturnType) ||
         IsFrameworkAsync(invoke.ReturnType));

    private static bool IsFrameworkAsync(ITypeSymbol type) =>
        type is INamedTypeSymbol named &&
        named.OriginalDefinition.ContainingType is null &&
        named.OriginalDefinition.ContainingNamespace.ToDisplayString() ==
            "System.Threading.Tasks" &&
        named.OriginalDefinition.Name is "Task" or "ValueTask" &&
        named.OriginalDefinition.Arity is 0 or 1;
}
