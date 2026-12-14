using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EffectSystem.Analyzers.Generation.EffectEnvironment;

/// <summary>診断を含む効果環境記述への変換</summary>
internal static class EffectEnvironmentDescriptionBuilder
{
    /// <summary>効果環境属性を特定するメタデータ名</summary>
    internal const string AttributeMetadataName = "EffectSystem.Domain.EffectEnvironmentAttribute";

    /// <summary>要求能力の基底インターフェースを特定するメタデータ名</summary>
    private const string RequirementsMetadataName = "EffectSystem.Domain.IEffectRequirements";

    /// <summary>部分型宣言の欠落を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor PartialRule = new(
        id: "EFFSYS005",
        title: "効果環境が partial で宣言されていない",
        messageFormat: "[EffectEnvironment] を付ける型と、その型を含むすべての型は partial で宣言する。"
            + "型 {0} は partial ではない。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://learn.microsoft.com/dotnet/csharp/language-reference/keywords/partial-type"
    );

    /// <summary>要求能力の欠落を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor RequirementRule = new(
        id: "EFFSYS006",
        title: "効果環境が要求能力を実装していない",
        messageFormat: "[EffectEnvironment] を付ける型 {0} は IRequire* interface を一つ以上実装する。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://learn.microsoft.com/dotnet/csharp/fundamentals/types/interfaces"
    );

    /// <summary>非互換な要求能力プロパティを報告する診断規則</summary>
    private static readonly DiagnosticDescriptor PropertyCollisionRule = new(
        id: "EFFSYS007",
        title: "要求能力の property が衝突している",
        messageFormat: "要求能力 {0} と {1} が互換でない property {2} を宣言している。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://learn.microsoft.com/dotnet/csharp/language-reference/compiler-messages/cs0229"
    );

    /// <summary>属性対象を診断可能な効果環境記述へ変換する処理</summary>
    /// <param name="context">属性対象の構文とシンボルを保持する文脈</param>
    /// <param name="cancellationToken">構文取得に使う <c>CancellationToken</c></param>
    /// <returns>生成対象外なら null、それ以外は効果環境の記述</returns>
    internal static EnvironmentDescription? Describe(
        GeneratorAttributeSyntaxContext context,
        CancellationToken cancellationToken
    )
    {
        if (
            context.TargetNode is not TypeDeclarationSyntax declaration
            || context.TargetSymbol is not INamedTypeSymbol type
        )
        {
            return null;
        }

        var location = declaration.Identifier.GetLocation();
        var nonPartialDeclaration = FirstNonPartialDeclaration(type, cancellationToken);
        if (nonPartialDeclaration is not null)
        {
            return EnvironmentDescription.Failed(
                PartialRule,
                nonPartialDeclaration.Identifier.GetLocation(),
                nonPartialDeclaration.Identifier.ValueText
            );
        }

        var requirementsMarker = context.SemanticModel.Compilation.GetTypeByMetadataName(
            RequirementsMetadataName
        );
        if (requirementsMarker is null)
            return null;

        var requirementInterfaces = RequirementInterfaceCollector.Collect(
            type,
            context.SemanticModel.Compilation,
            requirementsMarker,
            cancellationToken
        );
        if (requirementInterfaces.Count == 0)
            return EnvironmentDescription.Failed(RequirementRule, location, type.Name);

        var propertyFailure = CollectProperties(
            requirementInterfaces,
            location,
            out var properties
        );
        if (propertyFailure is not null)
            return propertyFailure;

        return EnvironmentDescription.Succeeded(
            new EnvironmentModel(
                type.ContainingNamespace.IsGlobalNamespace
                    ? null
                    : type.ContainingNamespace.ToDisplayString(),
                ContainingTypes(type),
                TypeDeclarationHeaderRestorer.Describe(type),
                properties,
                EffectEnvironmentNames.HintName(type)
            )
        );
    }

    /// <summary>要求インターフェースから生成プロパティを収集する処理</summary>
    /// <param name="requirementInterfaces">宣言順に展開した要求インターフェース列</param>
    /// <param name="location">プロパティ衝突を報告する位置</param>
    /// <param name="properties">重複を除いて収集した生成プロパティ列</param>
    /// <returns>非互換な同名プロパティがあれば失敗記述、それ以外は null</returns>
    private static EnvironmentDescription? CollectProperties(
        IReadOnlyList<INamedTypeSymbol> requirementInterfaces,
        Location location,
        out List<EnvironmentProperty> properties
    )
    {
        properties = [];
        var parameterNames = new HashSet<string>(StringComparer.Ordinal);
        var propertiesByName = new Dictionary<
            string,
            (IPropertySymbol Property, INamedTypeSymbol Requirement)
        >(StringComparer.Ordinal);
        foreach (var requirement in requirementInterfaces)
        {
            foreach (var property in requirement.GetMembers().OfType<IPropertySymbol>())
            {
                if (!propertiesByName.TryGetValue(property.Name, out var existing))
                {
                    propertiesByName.Add(property.Name, (property, requirement));
                    properties.Add(
                        new EnvironmentProperty(
                            property.Name,
                            property.Type.ToDisplayString(EffectEnvironmentNames.TypeDisplayFormat),
                            EffectEnvironmentNames.CreateParameterName(
                                property.Name,
                                parameterNames
                            )
                        )
                    );
                    continue;
                }

                if (SameSignature(existing.Property, property))
                    continue;

                return EnvironmentDescription.Failed(
                    PropertyCollisionRule,
                    location,
                    existing.Requirement.ToDisplayString(),
                    requirement.ToDisplayString(),
                    property.Name
                );
            }
        }

        return null;
    }

    /// <summary>生成対象を囲む型宣言列の構築</summary>
    /// <param name="type">生成対象の型</param>
    /// <returns>最も外側の型から対象型の親までを並べた宣言</returns>
    private static List<TypeDeclarationModel> ContainingTypes(INamedTypeSymbol type)
    {
        var containers = new List<TypeDeclarationModel>();
        for (
            var container = type.ContainingType;
            container is not null;
            container = container.ContainingType
        )
        {
            containers.Add(TypeDeclarationHeaderRestorer.Describe(container));
        }
        containers.Reverse();
        return containers;
    }

    /// <summary>部分型条件を破る宣言の探索</summary>
    /// <param name="type">生成対象の型</param>
    /// <param name="cancellationToken">構文取得に使う <c>CancellationToken</c></param>
    /// <returns>最初の非 partial 宣言、すべて partial なら null</returns>
    private static TypeDeclarationSyntax? FirstNonPartialDeclaration(
        INamedTypeSymbol type,
        CancellationToken cancellationToken
    )
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            foreach (var syntaxReference in current.DeclaringSyntaxReferences)
            {
                if (
                    syntaxReference.GetSyntax(cancellationToken)
                        is TypeDeclarationSyntax declaration
                    && !declaration.Modifiers.Any(SyntaxKind.PartialKeyword)
                )
                {
                    return declaration;
                }
            }
        }

        return null;
    }

    /// <summary>同名プロパティを一つへ畳めるかの判定</summary>
    /// <param name="left">先に収集したプロパティ</param>
    /// <param name="right">後から見つかったプロパティ</param>
    /// <returns>型、参照種別、アクセサー有無、引数数が一致すれば true</returns>
    private static bool SameSignature(IPropertySymbol left, IPropertySymbol right) =>
        SymbolEqualityComparer.IncludeNullability.Equals(left.Type, right.Type)
        && left.RefKind == right.RefKind
        && (left.GetMethod is null) == (right.GetMethod is null)
        && (left.SetMethod is null) == (right.SetMethod is null)
        && left.Parameters.Length == right.Parameters.Length;
}
