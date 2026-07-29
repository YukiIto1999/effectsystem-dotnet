using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;

namespace EffectSystem.Analyzers.Facts.RequirementType;

/// <summary>interfaceを依存関係の提供、列挙や値の読み取り、比較や値変換の用途に分類する</summary>
internal sealed class InterfaceContractClassifier
{
    private readonly FrameworkInterfaceCatalog _framework;
    private readonly INamedTypeSymbol? _effectRequirements;
    private readonly PurePolicyContractFacts _purePolicies;

    private InterfaceContractClassifier(Compilation compilation)
    {
        _framework = FrameworkInterfaceCatalog.Create(compilation);
        _effectRequirements =
            EffectRequirementsMarkerResolver.Resolve(compilation);
        _purePolicies = new PurePolicyContractFacts(
            _framework,
            compilation.GetTypeByMetadataName(
                EffectMetadataName + "`3"));
    }

    /// <summary>compilation に属する共有 classifier の構築</summary>
    /// <param name="compilation">symbol 解決元の compilation</param>
    /// <returns>解決済み framework catalog を持つ classifier</returns>
    internal static InterfaceContractClassifier Create(
        Compilation compilation) =>
        new(compilation);

    /// <summary>型またはそのジェネリック制約が、依存関係を提供するインターフェースかを判定する</summary>
    /// <param name="type">判定する型</param>
    /// <returns>依存関係を提供するインターフェースを含む場合は <c>true</c></returns>
    internal bool IsCapabilityContract(ITypeSymbol type) =>
        IsCapabilityContract(
            type,
            new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    /// <summary>interface の契約種別を返す</summary>
    /// <param name="type">分類する interface</param>
    /// <returns>契約の分類結果</returns>
    internal InterfaceContractKind Classify(INamedTypeSymbol type) =>
        Classify(
            type,
            new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    /// <summary>型の循環を避けながら、依存関係を提供するインターフェースかを判定する</summary>
    private bool IsCapabilityContract(
        ITypeSymbol type,
        HashSet<ITypeSymbol> visiting)
    {
        if (!visiting.Add(type))
            return false;

        try
        {
            if (type is ITypeParameterSymbol parameter)
            {
                return parameter.ConstraintTypes.Any(
                    constraint => IsCapabilityContract(
                        constraint,
                        visiting));
            }

            return type is INamedTypeSymbol
                {
                    TypeKind: TypeKind.Interface,
                } named &&
                Classify(named, visiting) ==
                InterfaceContractKind.Capability;
        }
        finally
        {
            visiting.Remove(type);
        }
    }

    /// <summary>型の循環を避けながら、依存関係を提供する値を含むかを判定する</summary>
    private bool ContainsCapabilityMaterial(
        ITypeSymbol type,
        HashSet<ITypeSymbol> visiting)
    {
        if (!visiting.Add(type))
            return false;

        try
        {
            if (type is ITypeParameterSymbol parameter)
            {
                return parameter.ConstraintTypes.Any(
                    constraint => ContainsCapabilityMaterial(
                        constraint,
                        visiting));
            }

            if (type is IArrayTypeSymbol array)
            {
                return ContainsCapabilityMaterial(
                    array.ElementType,
                    visiting);
            }

            if (type is not INamedTypeSymbol named)
                return false;

            if (named.TypeKind == TypeKind.Interface &&
                Classify(named, visiting) ==
                InterfaceContractKind.Capability)
            {
                return true;
            }

            return named.TypeArguments.Any(
                    argument => ContainsCapabilityMaterial(
                        argument,
                        visiting)) ||
                (named.ContainingType is { } containing &&
                 ContainsCapabilityMaterial(
                     containing,
                     visiting));
        }
        finally
        {
            visiting.Remove(type);
        }
    }

    /// <summary>解決済み symbol と source 面による契約分類</summary>
    private InterfaceContractKind Classify(
        INamedTypeSymbol type,
        HashSet<ITypeSymbol> visiting)
    {
        if (IsExactRequirementsMarker(type))
            return InterfaceContractKind.DataCarrier;

        if (IsDerivedRequirements(type))
            return InterfaceContractKind.Capability;

        var original = type.OriginalDefinition;
        if (_framework.DataCarriers.Contains(original))
        {
            return type.TypeArguments.Any(
                argument => ContainsCapabilityMaterial(
                    argument,
                    visiting))
                ? InterfaceContractKind.Capability
                : InterfaceContractKind.DataCarrier;
        }

        if (_framework.PurePolicies.Contains(original))
            return InterfaceContractKind.PurePolicy;

        if (FrameworkInterfaceCatalog.HasReservedPurePolicyName(original))
            return InterfaceContractKind.Capability;

        if (_purePolicies.IsPurePolicyContract(
                type,
                candidate => IsCapabilityContract(
                    candidate,
                    visiting)))
        {
            return InterfaceContractKind.PurePolicy;
        }

        return InterfaceContractKind.Capability;
    }

    /// <summary>要求能力 marker 自体の symbol identity 判定</summary>
    private bool IsExactRequirementsMarker(INamedTypeSymbol type) =>
        _effectRequirements is not null &&
        SymbolEqualityComparer.Default.Equals(
            type.OriginalDefinition,
            _effectRequirements);

    /// <summary>要求能力 marker の派生 contract 判定</summary>
    private bool IsDerivedRequirements(INamedTypeSymbol type) =>
        _effectRequirements is not null &&
        type.AllInterfaces.Any(
            inherited => SymbolEqualityComparer.Default.Equals(
                inherited.OriginalDefinition,
                _effectRequirements));
}
