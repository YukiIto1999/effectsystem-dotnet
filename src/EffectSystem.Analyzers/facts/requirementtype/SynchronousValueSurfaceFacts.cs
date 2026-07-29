using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using static EffectSystem.Analyzers.Facts.EffectDelegateFacts;

namespace EffectSystem.Analyzers.Facts.RequirementType;

/// <summary>比較や値変換用interfaceが公開する型を同期的に扱えるか判定する</summary>
internal sealed class SynchronousValueSurfaceFacts(
    FrameworkInterfaceCatalog framework,
    INamedTypeSymbol? effectType)
{
    /// <summary>型 surface が効果、非同期値、能力を含まないかの判定</summary>
    /// <param name="type">再帰的に検査する型</param>
    /// <param name="isCapabilityContract">依存関係を提供するインターフェースかを判定する関数</param>
    /// <returns>同期値 surface なら true</returns>
    internal bool IsSynchronousValue(
        ITypeSymbol type,
        Func<ITypeSymbol, bool> isCapabilityContract) =>
        IsSynchronousValue(
            type,
            isCapabilityContract,
            new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    /// <summary>循環する delegate と generic 型を有限に検査する</summary>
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
            return parameter.ConstraintTypes.All(
                constraint => IsSynchronousValue(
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
            IsEffectShapedDelegate(
                named,
                includeGenericTaskReturns: true))
        {
            return false;
        }

        if (named.TypeKind == TypeKind.Delegate &&
            named.DelegateInvokeMethod is { } invoke &&
            (invoke.ReturnsByRef ||
             invoke.ReturnsByRefReadonly ||
             invoke.Parameters.Any(parameter =>
                 parameter.RefKind != RefKind.None) ||
             !IsSynchronousValue(
                 invoke.ReturnType,
                 isCapabilityContract,
                 visited) ||
             invoke.Parameters.Any(parameter =>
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

    /// <summary>named 型と構築済み outer の同期値面判定</summary>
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

    /// <summary>outer 型の構築引数と original constraint が同期値面だけかの判定</summary>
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
}
