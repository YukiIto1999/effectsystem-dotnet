using Microsoft.CodeAnalysis;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;

namespace EffectSystem.Analyzers.Facts.RequirementTypes;

/// <summary>要求能力 marker 型の分類 facts</summary>
internal static class EffectRequirementTypeFacts
{
    /// <summary>要求能力 interface の判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns>要求能力 interface なら true</returns>
    internal static bool IsEffectRequirementsType(ITypeSymbol? type)
    {
        if (type is not INamedTypeSymbol
            {
                TypeKind: TypeKind.Interface,
            } named)
        {
            return false;
        }

        if (!named.Name.StartsWith("IRequire", StringComparison.Ordinal))
            return false;

        return named.AllInterfaces.Any(
            implemented =>
                implemented.ToDisplayString() ==
                EffectRequirementsMetadataName);
    }

    /// <summary>要求能力値型の判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns>要求能力値型なら true</returns>
    internal static bool IsEffectRequirementsValueType(ITypeSymbol type)
    {
        if (type is ITypeParameterSymbol parameter)
        {
            return parameter.ConstraintTypes.Any(
                IsEffectRequirementsValueType);
        }

        if (type.ToDisplayString() is
            EffectRequirementsMetadataName or NoRequirementsMetadataName)
        {
            return true;
        }

        if (type is not INamedTypeSymbol named)
            return false;

        return named.AllInterfaces.Any(
            implemented =>
                implemented.ToDisplayString() ==
                EffectRequirementsMetadataName);
    }
}
