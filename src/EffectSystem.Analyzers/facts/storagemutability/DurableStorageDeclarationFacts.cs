using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static EffectSystem.Analyzers.Facts.AnalyzerScope;

namespace EffectSystem.Analyzers.Facts.StorageMutability;

/// <summary>永続格納を生む宣言形の判定</summary>
internal static class DurableStorageDeclarationFacts
{
    /// <summary>compiler が backing field を生成する property 宣言の識別</summary>
    /// <param name="property">検査する property</param>
    /// <param name="cancellationToken">構文取得の中断通知</param>
    /// <returns>自動実装 property なら true</returns>
    internal static bool IsAutoProperty(
        IPropertySymbol property,
        CancellationToken cancellationToken)
    {
        if (property.IsAbstract ||
            property.PartialDefinitionPart is not null ||
            property.PartialImplementationPart is not null ||
            property.GetMethod?.IsExtern == true ||
            property.SetMethod?.IsExtern == true)
        {
            return false;
        }

        foreach (var syntaxReference in property.DeclaringSyntaxReferences)
        {
            if (syntaxReference.GetSyntax(cancellationToken) is
                    PropertyDeclarationSyntax declaration &&
                declaration.AccessorList is { } accessorList &&
                accessorList.Accessors.All(
                    accessor =>
                        accessor.Body is null &&
                        accessor.ExpressionBody is null))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>宣言から永続 property storage が生じるかの識別</summary>
    /// <param name="property">検査する property</param>
    /// <param name="cancellationToken">構文取得の中断通知</param>
    /// <returns>永続格納を持つ property なら true</returns>
    internal static bool IsDurableAutoProperty(
        IPropertySymbol property,
        CancellationToken cancellationToken)
    {
        if (IsAutoProperty(property, cancellationToken))
            return true;

        return property.DeclaringSyntaxReferences.Any(
            syntaxReference =>
                syntaxReference.GetSyntax(cancellationToken) is ParameterSyntax
                {
                    Parent: ParameterListSyntax
                    {
                        Parent: RecordDeclarationSyntax,
                    },
                });
    }

    /// <summary>record 以外の型宣言が値を capture できる constructor 引数の識別</summary>
    /// <param name="parameter">宣言形を調べる constructor 引数</param>
    /// <param name="cancellationToken">構文取得の中断通知</param>
    /// <returns>record 以外の primary constructor 引数なら true</returns>
    internal static bool IsClassPrimaryConstructorParameter(
        IParameterSymbol parameter,
        CancellationToken cancellationToken)
    {
        foreach (var syntaxReference in parameter.DeclaringSyntaxReferences)
        {
            if (syntaxReference.GetSyntax(cancellationToken) is ParameterSyntax
                {
                    Parent: ParameterListSyntax
                    {
                        Parent: TypeDeclarationSyntax declaration,
                    },
                } &&
                declaration is
                    ClassDeclarationSyntax or StructDeclarationSyntax)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>純粋核の source に属する field 宣言の識別</summary>
    /// <param name="field">所属を調べる field</param>
    /// <returns>純粋核に宣言された source field なら true</returns>
    internal static bool IsPureCoreDurableFieldDeclaration(
        IFieldSymbol field) =>
        field.Locations.Any(location => location.IsInSource) &&
        IsPureCore(NamespaceOf(field));

    /// <summary>純粋核で backing storage を生む property 宣言の識別</summary>
    /// <param name="property">所属を調べる property</param>
    /// <param name="cancellationToken">構文取得の中断通知</param>
    /// <returns>純粋核に宣言された永続 property なら true</returns>
    internal static bool IsPureCoreDurablePropertyDeclaration(
        IPropertySymbol property,
        CancellationToken cancellationToken) =>
        property.Locations.Any(location => location.IsInSource) &&
        IsPureCore(NamespaceOf(property)) &&
        IsDurableAutoProperty(property, cancellationToken);

    /// <summary>初期化経路を追跡できる property storage の識別</summary>
    /// <param name="property">格納形を調べる property</param>
    /// <returns>initializer または backing field を持つなら true</returns>
    internal static bool HasStablePropertyStorage(
        IPropertySymbol property)
    {
        if (property.DeclaringSyntaxReferences.Length == 0)
            return true;

        foreach (var syntaxReference in property.DeclaringSyntaxReferences)
        {
            if (syntaxReference.GetSyntax() is not
                PropertyDeclarationSyntax declaration)
            {
                continue;
            }
            if (declaration.Initializer is not null)
                return true;
            if (declaration.AccessorList is null)
                continue;

            var isAutoProperty =
                declaration.AccessorList.Accessors.All(
                    accessor =>
                        accessor.Body is null &&
                        accessor.ExpressionBody is null);

            if (isAutoProperty)
                return true;
        }

        return false;
    }
}
