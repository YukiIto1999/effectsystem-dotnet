using System.Collections.Concurrent;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.EffectOperationFacts;
using static EffectSystem.Analyzers.Facts.EffectCallbackProvenanceFacts;
using static EffectSystem.Analyzers.Facts.MethodBodyIndex;
using static EffectSystem.Analyzers.Facts.OperationTraversalFacts;
using static EffectSystem.Analyzers.Facts.RequirementType.RequirementTypeFacts;

namespace EffectSystem.Analyzers.Facts;

/// <summary><c>Effect</c> のコールバックから取得された依存関係の値を判定する</summary>
internal static class EffectDerivedMaterialFacts
{
    /// <summary>Effect callback 由来として記録済みの引数の識別</summary>
    internal static bool IsEffectDerivedParameter(
        IParameterSymbol parameter,
        ConcurrentDictionary<IMethodSymbol, byte> callbackMethods) =>
        parameter.ContainingSymbol is IMethodSymbol
        {
            MethodKind: MethodKind.AnonymousFunction,
        } method &&
        callbackMethods.ContainsKey(MethodBodyKey(method));

    /// <summary>宣言された型から依存関係を提供する値へ到達できるかを判定する</summary>
    internal static bool StaticallyProvidesMaterial(
        ITypeSymbol source,
        ITypeSymbol materialType) =>
        StaticallyProvidesMaterial(
            source,
            materialType,
            new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    /// <summary>型の循環を避けながら、依存関係を提供する値への到達経路を探す</summary>
    private static bool StaticallyProvidesMaterial(
        ITypeSymbol source,
        ITypeSymbol materialType,
        HashSet<ITypeSymbol> visited)
    {
        if (StaticallyIncludesRequirement(source, materialType))
            return true;
        if (!visited.Add(source) ||
            source is not INamedTypeSymbol named)
        {
            return false;
        }

        return named.TypeArguments.Any(argument =>
                StaticallyProvidesMaterial(
                    argument,
                    materialType,
                    visited)) ||
            named.GetMembers()
                .OfType<IPropertySymbol>()
                .Any(property =>
                    StaticallyProvidesMaterial(
                        property.Type,
                        materialType,
                        visited));
    }

    /// <summary>宣言先へ流入する Effect 由来値の識別</summary>
    internal static bool IsEffectDerivedValue(
        IOperation operation,
        ITypeSymbol declaredType,
        bool requireCompatibleSource,
        HashSet<ILocalSymbol> visited,
        ConcurrentDictionary<IMethodSymbol, byte> callbackMethods,
        RequirementType.InterfaceContractClassifier classifier) =>
        operation.Type is { } source &&
        (!requireCompatibleSource ||
         StaticallyProvidesMaterial(source, declaredType)) &&
        IsEffectDerivedValue(
            operation,
            visited,
            callbackMethods,
            classifier);

    /// <summary>operation 連鎖に現れる Effect 由来値の追跡</summary>
    private static bool IsEffectDerivedValue(
        IOperation operation,
        HashSet<ILocalSymbol> visited,
        ConcurrentDictionary<IMethodSymbol, byte> callbackMethods,
        RequirementType.InterfaceContractClassifier classifier)
    {
        operation = UnwrapParentheses(operation);
        if (operation is IConversionOperation conversion)
        {
            if (conversion.Type is { } target &&
                IsCapabilityContract(target, classifier) &&
                (conversion.Operand.Type is not { } source ||
                 !StaticallyIncludesRequirement(source, target)))
            {
                return false;
            }

            return IsEffectDerivedValue(
                conversion.Operand,
                visited,
                callbackMethods,
                classifier);
        }

        return operation switch
        {
            IParameterReferenceOperation parameter =>
                IsEffectDerivedParameter(
                    parameter,
                    callbackMethods),
            ILocalReferenceOperation local
                when visited.Add(local.Local) =>
                    IsEffectDerivedLocal(
                        operation,
                        local.Local,
                        visited,
                        callbackMethods,
                        classifier),
            IPropertyReferenceOperation
                {
                    Instance: { } instance,
                } => IsEffectDerivedValue(
                    instance,
                    visited,
                    callbackMethods,
                    classifier),
            IFieldReferenceOperation
                {
                    Instance: { } instance,
                } => IsEffectDerivedValue(
                    instance,
                    visited,
                    callbackMethods,
                    classifier),
            IInvocationOperation
                {
                    Instance: { } instance,
                } => IsEffectDerivedValue(
                    instance,
                    visited,
                    callbackMethods,
                    classifier),
            _ => false,
        };
    }

    /// <summary>parameter が既知の Effect callback から供給されたかの判定</summary>
    private static bool IsEffectDerivedParameter(
        IParameterReferenceOperation parameter,
        ConcurrentDictionary<IMethodSymbol, byte> callbackMethods)
    {
        if (IsEffectDerivedParameter(
            parameter.Parameter,
            callbackMethods))
        {
            return true;
        }

        for (IOperation? current = parameter;
             current is not null;
             current = current.Parent)
        {
            if (current is IAnonymousFunctionOperation function &&
                ContainsParameter(function, parameter.Parameter))
            {
                return IsEffectDerivedCallbackParameter(function);
            }
        }

        return false;
    }

    /// <summary>local 宣言値をたどる Effect 由来判定</summary>
    private static bool IsEffectDerivedLocal(
        IOperation operation,
        ILocalSymbol local,
        HashSet<ILocalSymbol> visited,
        ConcurrentDictionary<IMethodSymbol, byte> callbackMethods,
        RequirementType.InterfaceContractClassifier classifier)
    {
        var finder = new LocalValueFlow.LocalDeclarationFinder(local);
        finder.Visit(RootOf(operation));
        return finder.Match?.Initializer?.Value is { } initializer &&
            IsEffectDerivedValue(
                initializer,
                visited,
                callbackMethods,
                classifier);
    }
}
