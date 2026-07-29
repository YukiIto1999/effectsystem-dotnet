using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Policies;

/// <summary>source symbol による純粋方針 contract と surface の判定</summary>
internal sealed class SourcePurePolicyFacts
{
    private readonly INamedTypeSymbol? effectRequirements;
    private readonly SourcePolicyFrameworkCatalog framework;
    private readonly SourceSynchronousValueFacts synchronous;

    internal SourcePurePolicyFacts(Compilation compilation)
    {
        framework = SourcePolicyFrameworkCatalog.Create(compilation);
        effectRequirements = compilation.GetTypeByMetadataName(
            "EffectSystem.Domain.IEffectRequirements");
        synchronous = new SourceSynchronousValueFacts(
            framework,
            compilation.GetTypeByMetadataName(
                "EffectSystem.Domain.Effect`3"));
    }

    internal bool ContainsPurePolicy(ITypeSymbol type) =>
        ContainsPurePolicy(
            type,
            new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    private bool ContainsPurePolicy(
        ITypeSymbol type,
        HashSet<ITypeSymbol> visited)
    {
        if (!visited.Add(type))
            return false;
        if (type is IArrayTypeSymbol array)
            return ContainsPurePolicy(array.ElementType, visited);
        if (type is ITypeParameterSymbol parameter)
        {
            return parameter.ConstraintTypes.Any(constraint =>
                ContainsPurePolicy(constraint, visited));
        }

        return type is INamedTypeSymbol named &&
            (named.TypeKind == TypeKind.Interface &&
             IsPurePolicy(named) ||
             IsPolicyProvider(named) ||
             named.TypeArguments.Any(argument =>
                 ContainsPurePolicy(argument, visited)) ||
             named.ContainingType is { } containing &&
             ContainsPurePolicy(containing, visited));
    }

    /// <summary>具象型が比較方針または source-owned 方針を提供するかの判定</summary>
    internal bool IsPolicyProvider(INamedTypeSymbol type) =>
        type.TypeKind != TypeKind.Interface &&
        type.AllInterfaces.Any(contract =>
            framework.ComparerPolicies.Contains(contract.OriginalDefinition) ||
            !framework.PurePolicies.Contains(contract.OriginalDefinition) &&
            IsPurePolicy(contract));

    private bool IsPurePolicy(INamedTypeSymbol type) =>
        IsPurePolicy(
            type,
            new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    private bool IsPurePolicy(
        INamedTypeSymbol type,
        HashSet<ITypeSymbol> visited)
    {
        var original = type.OriginalDefinition;
        if (framework.PurePolicies.Contains(original))
            return true;
        if (original.DeclaredAccessibility != Accessibility.Internal ||
            !original.Locations.Any(location => location.IsInSource) ||
            !PurePolicyNamespacePolicy.IsDomain(
                original.ContainingNamespace.ToDisplayString()) ||
            SourcePolicyFrameworkCatalog.HasReservedPurePolicyName(original))
        {
            return false;
        }

        if (!visited.Add(type))
            return true;

        bool IsCapability(ITypeSymbol candidate) =>
            IsCapabilityContract(candidate, visited);
        var result = original.TypeParameters.All(parameter =>
                synchronous.IsSynchronousValue(parameter, IsCapability)) &&
            type.TypeArguments.All(argument =>
                synchronous.IsSynchronousValue(argument, IsCapability)) &&
            HasSynchronousContainingTypeSurface(
                type.ContainingType,
                IsCapability) &&
            type.GetMembers().All(member =>
                IsSynchronousValueTransformation(member, IsCapability)) &&
            type.Interfaces.All(inherited => IsPurePolicy(inherited, visited)) &&
            HasValueTransformation(
                type,
                new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));
        visited.Remove(type);
        return result;
    }

    private bool IsCapabilityContract(
        ITypeSymbol type,
        HashSet<ITypeSymbol> visiting)
    {
        if (type is ITypeParameterSymbol parameter)
        {
            return parameter.ConstraintTypes.Any(constraint =>
                IsCapabilityContract(constraint, visiting));
        }
        if (type is not INamedTypeSymbol { TypeKind: TypeKind.Interface } named)
            return false;
        if (IsExactRequirementsMarker(named))
            return false;
        if (IsDerivedRequirements(named))
            return true;
        if (framework.DataCarriers.Contains(named.OriginalDefinition))
        {
            return named.TypeArguments.Any(argument =>
                IsCapabilityContract(argument, visiting));
        }

        return !IsPurePolicy(named, visiting);
    }

    private bool IsSynchronousValueTransformation(
        ISymbol member,
        Func<ITypeSymbol, bool> isCapability) =>
        member switch
        {
            IMethodSymbol { AssociatedSymbol: IPropertySymbol property } =>
                IsSynchronousProperty(property, isCapability),
            IMethodSymbol { AssociatedSymbol: not null } => false,
            IMethodSymbol method when IsValueTransformation(method) =>
                synchronous.IsSynchronousValue(method.ReturnType, isCapability) &&
                method.Parameters.All(parameter =>
                    synchronous.IsSynchronousValue(parameter.Type, isCapability)) &&
                method.TypeParameters.All(parameter =>
                    synchronous.IsSynchronousValue(parameter, isCapability)),
            IPropertySymbol property =>
                IsSynchronousProperty(property, isCapability),
            _ => false,
        };

    private bool IsSynchronousProperty(
        IPropertySymbol property,
        Func<ITypeSymbol, bool> isCapability) =>
        property.SetMethod is null &&
        !property.ReturnsByRef &&
        !property.ReturnsByRefReadonly &&
        synchronous.IsSynchronousValue(property.Type, isCapability) &&
        property.Parameters.All(parameter =>
            parameter.RefKind == RefKind.None &&
            synchronous.IsSynchronousValue(parameter.Type, isCapability));

    private bool HasSynchronousContainingTypeSurface(
        INamedTypeSymbol? type,
        Func<ITypeSymbol, bool> isCapability) =>
        type is null ||
        (type.OriginalDefinition.TypeParameters.All(parameter =>
             synchronous.IsSynchronousValue(parameter, isCapability)) &&
         type.TypeArguments.All(argument =>
             synchronous.IsSynchronousValue(argument, isCapability)) &&
         HasSynchronousContainingTypeSurface(
             type.ContainingType,
             isCapability));

    private bool HasValueTransformation(
        INamedTypeSymbol type,
        HashSet<ITypeSymbol> visited)
    {
        var original = type.OriginalDefinition;
        if (framework.PurePolicies.Contains(original))
            return true;
        if (!visited.Add(original))
            return false;
        return type.GetMembers().OfType<IMethodSymbol>().Any(IsValueTransformation) ||
            type.Interfaces.Any(inherited =>
                HasValueTransformation(inherited, visited));
    }

    private static bool IsValueTransformation(IMethodSymbol method) =>
        method.MethodKind == MethodKind.Ordinary &&
        !method.ReturnsVoid &&
        !method.ReturnsByRef &&
        !method.ReturnsByRefReadonly &&
        method.Parameters.Length > 0 &&
        method.Parameters.All(parameter => parameter.RefKind == RefKind.None);

    private bool IsExactRequirementsMarker(INamedTypeSymbol type) =>
        effectRequirements is not null &&
        SymbolEqualityComparer.Default.Equals(
            type.OriginalDefinition,
            effectRequirements);

    private bool IsDerivedRequirements(INamedTypeSymbol type) =>
        effectRequirements is not null &&
        type.AllInterfaces.Any(inherited =>
            SymbolEqualityComparer.Default.Equals(
                inherited.OriginalDefinition,
                effectRequirements));
}
