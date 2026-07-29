using Microsoft.CodeAnalysis;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;

namespace EffectSystem.Analyzers.Facts.RequirementType;

/// <summary>正規 EffectSystem assembly から要求能力 marker を解決する処理</summary>
internal static class EffectRequirementsMarkerResolver
{
    /// <summary>consumer では参照 symbol、本体では source symbol を返す</summary>
    /// <param name="compilation">marker を利用する compilation</param>
    /// <returns>正規 assembly に属する marker、または null</returns>
    internal static INamedTypeSymbol? Resolve(Compilation compilation)
    {
        foreach (var reference in compilation.References)
        {
            if (compilation.GetAssemblyOrModuleSymbol(reference) is
                    IAssemblySymbol
                    {
                        Identity.Name: EffectSystemAssemblyName,
                    } assembly &&
                ResolveFromAssembly(
                    assembly,
                    requireSource: false) is { } marker)
            {
                return marker;
            }
        }

        return compilation.Assembly.Identity.Name ==
                EffectSystemAssemblyName
            ? ResolveFromAssembly(
                compilation.Assembly,
                requireSource: true)
            : null;
    }

    /// <summary>assembly 所有の marker と Effect 型が正規 shape かの判定</summary>
    private static INamedTypeSymbol? ResolveFromAssembly(
        IAssemblySymbol assembly,
        bool requireSource)
    {
        var marker = assembly.GetTypeByMetadataName(
            EffectRequirementsMetadataName);
        var effect = assembly.GetTypeByMetadataName(
            EffectMetadataName + "`3");
        if (marker is not
            {
                TypeKind: TypeKind.Interface,
                DeclaredAccessibility: Accessibility.Public,
            } ||
            effect is not
            {
                TypeKind: TypeKind.Struct,
                DeclaredAccessibility: Accessibility.Public,
            } ||
            !IsOwnedBy(marker, assembly) ||
            !IsOwnedBy(effect, assembly))
        {
            return null;
        }

        if (requireSource &&
            (!marker.Locations.Any(location => location.IsInSource) ||
             !effect.Locations.Any(location => location.IsInSource)))
        {
            return null;
        }

        return marker.OriginalDefinition;
    }

    /// <summary>型 symbol が指定 assembly に直接属するかの判定</summary>
    private static bool IsOwnedBy(
        INamedTypeSymbol type,
        IAssemblySymbol assembly) =>
        type.ContainingType is null &&
        SymbolEqualityComparer.Default.Equals(
            type.ContainingAssembly,
            assembly);
}
