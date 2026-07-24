using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using EffectSystem.Analyzers.Facts.LocalValueFlow;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.AnalyzerScope;
using static EffectSystem.Analyzers.Facts.CapabilityMaterialFacts;
using static EffectSystem.Analyzers.Facts.EffectDelegateFacts;
using static EffectSystem.Analyzers.Facts.EffectOperationFacts;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;
using static EffectSystem.Analyzers.Facts.MethodBodyIndex;
using static EffectSystem.Analyzers.Facts.OperationTraversalFacts;
using static EffectSystem.Analyzers.Facts.RequirementType.RequirementTypeFacts;
using static EffectSystem.Analyzers.Facts.StorageMutability.StorageMutabilityFacts;

namespace EffectSystem.Analyzers.Facts;
/// <summary>依存関係を提供する値の宣言元を判定する</summary>
internal static class CapabilityMaterialFacts
{

    /// <summary>能力宣言として検査する pattern local の抽出</summary>
    /// <param name="operation">変数宣言を含み得る pattern operation</param>
    /// <returns>pattern が宣言するローカル変数または null</returns>
    internal static ILocalSymbol? DeclaredPatternLocal(IOperation operation) =>
        operation switch
        {
            IDeclarationPatternOperation { DeclaredSymbol: ILocalSymbol declared } => declared,
            IRecursivePatternOperation { DeclaredSymbol: ILocalSymbol declared } => declared,
            _ => null,
        };

    /// <summary>依存関係を提供する値を保持してよい宣言かを判定する</summary>
    /// <param name="symbol">能力を保持する宣言シンボル</param>
    /// <param name="materialType">宣言に現れる、依存関係を提供する値の型</param>
    /// <returns>規律上許可された宣言なら true</returns>
    internal static bool IsSanctionedCapabilityMaterial(ISymbol symbol, ITypeSymbol materialType)
    {
        if (ContainsEffectShapedDelegate(materialType))
            return IsEffectSystemDefinitionSymbol(symbol);

        return IsDependencyInterface(materialType) &&
            IsSanctionedCapabilityMaterialContainer(symbol);
    }

    /// <summary>依存関係を提供する値の保持を許可する型かを判定する</summary>
    /// <param name="symbol">保持場所を表す宣言シンボル</param>
    /// <returns>許可された宣言コンテナなら true</returns>
    internal static bool IsSanctionedCapabilityMaterialContainer(ISymbol symbol)
    {
        var containingType = symbol.ContainingType;
        if (containingType is null)
            return true;
        if (containingType.TypeKind == TypeKind.Interface)
        {
            if (symbol is ILocalSymbol)
                return false;
            if (symbol is IParameterSymbol
                {
                    ContainingSymbol: IMethodSymbol
                    {
                        MethodKind: MethodKind.LocalFunction or MethodKind.AnonymousFunction,
                    },
                })
            {
                return false;
            }

            return true;
        }

        return false;
    }

    /// <summary>Effect callback 由来として記録済みの引数の識別</summary>
    /// <param name="parameter">由来を調べる引数</param>
    /// <param name="effectDerivedCallbackMethods">Effect 由来 callback 本体の索引</param>
    /// <returns>記録済み callback の引数なら true</returns>
    internal static bool IsEffectDerivedParameter(
        IParameterSymbol parameter,
        ConcurrentDictionary<IMethodSymbol, byte> effectDerivedCallbackMethods)
    {
        return parameter.ContainingSymbol is IMethodSymbol
            {
                MethodKind: MethodKind.AnonymousFunction,
            } method &&
            effectDerivedCallbackMethods.ContainsKey(MethodBodyKey(method));
    }

    /// <summary>宣言型から静的に到達できる能力 material の識別</summary>
    /// <param name="source">探索起点の型</param>
    /// <param name="materialType">到達を確認する能力 material 型</param>
    /// <returns>宣言面から能力 material へ到達できるなら true</returns>
    internal static bool StaticallyProvidesMaterial(ITypeSymbol source, ITypeSymbol materialType) =>
        StaticallyProvidesMaterial(
            source,
            materialType,
            new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    /// <summary>循環を抑止した能力 material 到達性の探索</summary>
    /// <param name="source">現在の探索対象型</param>
    /// <param name="materialType">到達を確認する能力 material 型</param>
    /// <param name="visited">探索済み型の集合</param>
    /// <returns>宣言面から能力 material へ到達できるなら true</returns>
    internal static bool StaticallyProvidesMaterial(
        ITypeSymbol source,
        ITypeSymbol materialType,
        HashSet<ITypeSymbol> visited)
    {
        if (StaticallyIncludesRequirement(source, materialType))
            return true;

        if (!visited.Add(source) || source is not INamedTypeSymbol named)
            return false;

        return named.TypeArguments.Any(
                typeArgument =>
                    StaticallyProvidesMaterial(
                        typeArgument,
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
    /// <param name="operation">値を生成する operation</param>
    /// <param name="declaredType">値を受ける宣言型</param>
    /// <param name="requireCompatibleSource">宣言型との静的適合を要求するかの真偽</param>
    /// <param name="visited">追跡済みローカル変数の集合</param>
    /// <param name="effectDerivedCallbackMethods">Effect 由来 callback 本体の索引</param>
    /// <returns>Effect callback から導出された値なら true</returns>
    internal static bool IsEffectDerivedValue(
        IOperation operation,
        ITypeSymbol declaredType,
        bool requireCompatibleSource,
        HashSet<ILocalSymbol> visited,
        ConcurrentDictionary<IMethodSymbol, byte> effectDerivedCallbackMethods)
    {
        return operation.Type is { } source &&
            (!requireCompatibleSource || StaticallyProvidesMaterial(source, declaredType)) &&
            IsEffectDerivedValue(operation, visited, effectDerivedCallbackMethods);
    }

    /// <summary>operation 連鎖に現れる Effect 由来値の追跡</summary>
    /// <param name="operation">由来を調べる operation</param>
    /// <param name="visited">追跡済みローカル変数の集合</param>
    /// <param name="effectDerivedCallbackMethods">Effect 由来 callback 本体の索引</param>
    /// <returns>Effect callback から導出された値なら true</returns>
    internal static bool IsEffectDerivedValue(
        IOperation operation,
        HashSet<ILocalSymbol> visited,
        ConcurrentDictionary<IMethodSymbol, byte> effectDerivedCallbackMethods)
    {
        operation = UnwrapParentheses(operation);

        if (operation is IConversionOperation conversion)
        {
            if (conversion.Type is { } target &&
                IsDependencyInterface(target) &&
                (conversion.Operand.Type is not { } source || !StaticallyIncludesRequirement(source, target)))
            {
                return false;
            }

            return IsEffectDerivedValue(conversion.Operand, visited, effectDerivedCallbackMethods);
        }

        switch (operation)
        {
            case IParameterReferenceOperation parameter:
                if (parameter.Parameter.ContainingSymbol is IMethodSymbol method &&
                    effectDerivedCallbackMethods.ContainsKey(MethodBodyKey(method)))
                {
                    return true;
                }

                for (IOperation? current = parameter; current is not null; current = current.Parent)
                {
                    if (current is IAnonymousFunctionOperation function && ContainsParameter(function, parameter.Parameter))
                        return IsEffectDerivedCallbackParameter(function);
                }

                return false;
            case ILocalReferenceOperation local when visited.Add(local.Local):
                var finder = new LocalDeclarationFinder(local.Local);
                finder.Visit(RootOf(operation));
                return finder.Match?.Initializer?.Value is { } initializer &&
                    IsEffectDerivedValue(initializer, visited, effectDerivedCallbackMethods);
            case IPropertyReferenceOperation property when property.Instance is not null:
                return IsEffectDerivedValue(property.Instance, visited, effectDerivedCallbackMethods);
            case IFieldReferenceOperation field when field.Instance is not null:
                return IsEffectDerivedValue(field.Instance, visited, effectDerivedCallbackMethods);
            case IInvocationOperation invocation when invocation.Instance is not null:
                return IsEffectDerivedValue(invocation.Instance, visited, effectDerivedCallbackMethods);
            default:
                return false;
        }
    }

    /// <summary>Effect callback から供給される匿名関数引数の識別</summary>
    /// <param name="function">引数供給元を調べる匿名関数</param>
    /// <returns>Effect 由来値を受け取る callback なら true</returns>
    internal static bool IsEffectDerivedCallbackParameter(IAnonymousFunctionOperation function)
    {
        var invocation = AssociatedInvocation(function);
        if (invocation is null)
            return false;

        if (IsEffectAccessInvocation(invocation))
            return true;

        return (invocation.TargetMethod.Name == "Bind" || invocation.TargetMethod.Name == "SelectMany") &&
            IsEffectType(invocation.Instance?.Type) &&
            !IsNoRequirementsEffect(invocation.Instance?.Type);
    }

    /// <summary>匿名関数が所有する引数シンボルの照合</summary>
    /// <param name="function">所有関係を調べる匿名関数</param>
    /// <param name="parameter">照合する引数シンボル</param>
    /// <returns>匿名関数の引数に含まれるなら true</returns>
    internal static bool ContainsParameter(IAnonymousFunctionOperation function, IParameterSymbol parameter)
    {
        return function.Symbol.Parameters.Any(
            candidate =>
                SymbolEqualityComparer.Default.Equals(candidate, parameter));
    }

}
