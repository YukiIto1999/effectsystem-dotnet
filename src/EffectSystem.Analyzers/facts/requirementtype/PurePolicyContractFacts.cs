using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using static EffectSystem.Analyzers.Facts.AnalyzerScope;

namespace EffectSystem.Analyzers.Facts.RequirementType;

/// <summary>ソースコードで定義されたインターフェースが、同期的な値変換だけを公開するか判定する</summary>
internal sealed class PurePolicyContractFacts(
    FrameworkInterfaceCatalog framework,
    INamedTypeSymbol? effectType)
{
    private readonly SynchronousValueSurfaceFacts _surface =
        new(framework, effectType);

    /// <summary>internal Domain interface が同期値変換面だけを持つかの判定</summary>
    /// <param name="type">判定する interface</param>
    /// <param name="isCapabilityContract">公開型が依存関係を提供するインターフェースを含むか判定する関数</param>
    /// <returns>source-owned pure policy なら true</returns>
    internal bool IsPurePolicyContract(
        INamedTypeSymbol type,
        Func<ITypeSymbol, bool> isCapabilityContract) =>
        IsPurePolicyContract(
            type,
            isCapabilityContract,
            new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    /// <summary>継承の循環を避けながら比較・値変換用interfaceの条件を再帰的に判定する</summary>
    private bool IsPurePolicyContract(
        INamedTypeSymbol type,
        Func<ITypeSymbol, bool> isCapabilityContract,
        HashSet<ITypeSymbol> visited)
    {
        var original = type.OriginalDefinition;
        if (framework.PurePolicies.Contains(original))
            return true;

        if (original.DeclaredAccessibility != Accessibility.Internal ||
            !original.Locations.Any(location => location.IsInSource) ||
            !IsDomain(NamespaceOf(original)))
        {
            return false;
        }

        if (!visited.Add(type))
            return true;

        return original.TypeParameters.All(
                parameter => _surface.IsSynchronousValue(
                    parameter,
                    isCapabilityContract)) &&
            type.TypeArguments.All(
                argument => _surface.IsSynchronousValue(
                    argument,
                    isCapabilityContract)) &&
            HasSynchronousContainingTypeSurface(
                type.ContainingType,
                isCapabilityContract) &&
            type.GetMembers().All(
                member => IsSynchronousValueTransformation(
                    member,
                    isCapabilityContract)) &&
            type.Interfaces.All(
                inherited => IsPurePolicyContract(
                    inherited,
                    isCapabilityContract,
                    visited)) &&
            HasValueTransformation(
                type,
                new HashSet<ITypeSymbol>(
                    SymbolEqualityComparer.Default));
    }

    /// <summary>member が同期値変換だけを公開するかの判定</summary>
    private bool IsSynchronousValueTransformation(
        ISymbol member,
        Func<ITypeSymbol, bool> isCapabilityContract) =>
        member switch
        {
            IMethodSymbol
                {
                    AssociatedSymbol: IPropertySymbol property,
                } => IsSynchronousValueProperty(
                    property,
                    isCapabilityContract),
            IMethodSymbol { AssociatedSymbol: not null } => false,
            IMethodSymbol method
                when IsValueTransformation(method) =>
                _surface.IsSynchronousValue(
                    method.ReturnType,
                    isCapabilityContract) &&
                method.Parameters.All(parameter =>
                    _surface.IsSynchronousValue(
                        parameter.Type,
                        isCapabilityContract)) &&
                method.TypeParameters.All(parameter =>
                    _surface.IsSynchronousValue(
                        parameter,
                        isCapabilityContract)),
            IPropertySymbol property =>
                IsSynchronousValueProperty(
                    property,
                    isCapabilityContract),
            IEventSymbol => false,
            _ => false,
        };

    /// <summary>getter-only property が同期値 surface だけを公開するかの判定</summary>
    private bool IsSynchronousValueProperty(
        IPropertySymbol property,
        Func<ITypeSymbol, bool> isCapabilityContract) =>
        property.SetMethod is null &&
        !property.ReturnsByRef &&
        !property.ReturnsByRefReadonly &&
        _surface.IsSynchronousValue(
            property.Type,
            isCapabilityContract) &&
        property.Parameters.All(parameter =>
            parameter.RefKind == RefKind.None &&
            _surface.IsSynchronousValue(
                parameter.Type,
                isCapabilityContract));

    /// <summary>outer 型の構築引数と original constraint が同期値面だけかの判定</summary>
    private bool HasSynchronousContainingTypeSurface(
        INamedTypeSymbol? containingType,
        Func<ITypeSymbol, bool> isCapabilityContract)
    {
        if (containingType is null)
            return true;

        return containingType.OriginalDefinition.TypeParameters.All(
                parameter => _surface.IsSynchronousValue(
                    parameter,
                    isCapabilityContract)) &&
            containingType.TypeArguments.All(
                argument => _surface.IsSynchronousValue(
                    argument,
                    isCapabilityContract)) &&
            HasSynchronousContainingTypeSurface(
                containingType.ContainingType,
                isCapabilityContract);
    }

    /// <summary>自身または継承方針に値変換 method が存在するかの判定</summary>
    private bool HasValueTransformation(
        INamedTypeSymbol type,
        HashSet<ITypeSymbol> visited)
    {
        var original = type.OriginalDefinition;
        if (framework.PurePolicies.Contains(original))
            return true;
        if (!visited.Add(original))
            return false;

        return type.GetMembers()
                .OfType<IMethodSymbol>()
                .Any(IsValueTransformation) ||
            type.Interfaces.Any(
                inherited => HasValueTransformation(
                    inherited,
                    visited));
    }

    /// <summary>ordinary method が入力を持つ値変換かの判定</summary>
    private static bool IsValueTransformation(
        IMethodSymbol method) =>
        method.MethodKind == MethodKind.Ordinary &&
        !method.ReturnsVoid &&
        !method.ReturnsByRef &&
        !method.ReturnsByRefReadonly &&
        method.Parameters.Length > 0 &&
        method.Parameters.All(parameter =>
            parameter.RefKind == RefKind.None);
}
