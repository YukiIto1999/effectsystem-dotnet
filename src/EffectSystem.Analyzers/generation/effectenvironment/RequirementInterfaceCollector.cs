using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EffectSystem.Analyzers.Generation.EffectEnvironment;

/// <summary>継承展開済み要求インターフェース列の収集</summary>
internal static class RequirementInterfaceCollector
{
    /// <summary>対象型が宣言した要求インターフェース階層の収集</summary>
    /// <param name="type">要求インターフェースを実装する生成対象</param>
    /// <param name="compilation">構文順と型情報を解決するコンパイル</param>
    /// <param name="requirementsMarker">要求能力の基底インターフェース</param>
    /// <param name="cancellationToken">構文取得に使う <c>CancellationToken</c></param>
    /// <returns>宣言順と継承順を保って重複を除いた要求インターフェース列</returns>
    internal static List<INamedTypeSymbol> Collect(
        INamedTypeSymbol type,
        Compilation compilation,
        INamedTypeSymbol requirementsMarker,
        CancellationToken cancellationToken)
    {
        var requirements = new List<INamedTypeSymbol>();
        var visited =
            new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        var syntaxTreeOrder = compilation.SyntaxTrees
            .Select((tree, index) => (tree, index))
            .ToDictionary(item => item.tree, item => item.index);

        foreach (var syntaxReference in type.DeclaringSyntaxReferences
                     .OrderBy(reference =>
                         syntaxTreeOrder[reference.SyntaxTree])
                     .ThenBy(reference => reference.Span.Start))
        {
            if (syntaxReference.GetSyntax(cancellationToken) is not
                    TypeDeclarationSyntax declaration ||
                declaration.BaseList is null)
            {
                continue;
            }

            var semanticModel =
                compilation.GetSemanticModel(declaration.SyntaxTree);
            foreach (var baseType in declaration.BaseList.Types)
            {
                if (semanticModel.GetTypeInfo(
                        baseType.Type,
                        cancellationToken).Type is not
                        INamedTypeSymbol candidate ||
                    candidate.TypeKind != TypeKind.Interface ||
                    !IsRequirementInterface(candidate, requirementsMarker))
                {
                    continue;
                }

                AppendHierarchy(
                    candidate,
                    requirementsMarker,
                    visited,
                    requirements);
            }
        }

        return requirements;
    }

    /// <summary>要求インターフェース階層を重複なく収集する再帰処理</summary>
    /// <param name="candidate">現在調べるインターフェース</param>
    /// <param name="requirementsMarker">要求能力の基底インターフェース</param>
    /// <param name="visited">訪問済みのインターフェース集合</param>
    /// <param name="requirements">収集した要求インターフェース列</param>
    private static void AppendHierarchy(
        INamedTypeSymbol candidate,
        INamedTypeSymbol requirementsMarker,
        HashSet<INamedTypeSymbol> visited,
        List<INamedTypeSymbol> requirements)
    {
        if (!visited.Add(candidate))
            return;

        if (IsRequirementInterface(candidate, requirementsMarker))
            requirements.Add(candidate);

        foreach (var inherited in candidate.Interfaces)
        {
            AppendHierarchy(
                inherited,
                requirementsMarker,
                visited,
                requirements);
        }
    }

    /// <summary>要求能力として扱えるインターフェースの識別</summary>
    /// <param name="candidate">判定するインターフェース</param>
    /// <param name="requirementsMarker">要求能力の基底インターフェース</param>
    /// <returns>要求能力の命名規則と基底契約を満たせば true</returns>
    private static bool IsRequirementInterface(
        INamedTypeSymbol candidate,
        INamedTypeSymbol requirementsMarker) =>
        candidate.Name.StartsWith("IRequire", StringComparison.Ordinal) &&
        candidate.AllInterfaces.Any(
            implemented =>
                SymbolEqualityComparer.Default.Equals(
                    implemented,
                    requirementsMarker));
}
