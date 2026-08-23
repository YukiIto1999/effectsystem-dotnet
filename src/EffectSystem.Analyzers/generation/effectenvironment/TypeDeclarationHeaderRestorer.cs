using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Generation.EffectEnvironment;

/// <summary>型シンボルからの部分型宣言ヘッダー復元</summary>
internal static class TypeDeclarationHeaderRestorer
{
    /// <summary>型シンボルから再宣言可能なヘッダー情報を復元する処理</summary>
    /// <param name="type">復元する型シンボル</param>
    /// <returns>部分型宣言の構成要素</returns>
    internal static TypeDeclarationModel Describe(INamedTypeSymbol type) =>
        new(
            AccessibilityText(type.DeclaredAccessibility),
            ModifiersText(type),
            TypeKeyword(type),
            EffectEnvironmentNames.EscapeIdentifier(type.Name) +
            TypeParameters(type));

    /// <summary>宣言アクセシビリティを C# 構文へ変換する処理</summary>
    /// <param name="accessibility">型シンボルの宣言アクセシビリティ</param>
    /// <returns>型宣言へ書き込むアクセシビリティ</returns>
    private static string AccessibilityText(Accessibility accessibility) =>
        accessibility switch
        {
            Accessibility.Public => "public",
            Accessibility.Internal => "internal",
            Accessibility.Private => "private",
            Accessibility.Protected => "protected",
            Accessibility.ProtectedAndInternal => "private protected",
            Accessibility.ProtectedOrInternal => "protected internal",
            _ => "internal",
        };

    /// <summary>型特性から部分型の修飾子列を復元する処理</summary>
    /// <param name="type">修飾子を復元する型シンボル</param>
    /// <returns>partial を含む型修飾子列</returns>
    private static string ModifiersText(INamedTypeSymbol type)
    {
        if (type.IsStatic)
            return "static partial";

        var modifiers = new List<string>();
        if (type.TypeKind == TypeKind.Struct && type.IsReadOnly)
            modifiers.Add("readonly");
        if (type.TypeKind != TypeKind.Struct)
        {
            if (type.IsAbstract)
                modifiers.Add("abstract");
            if (type.IsSealed)
                modifiers.Add("sealed");
        }
        modifiers.Add("partial");
        return string.Join(" ", modifiers);
    }

    /// <summary>型シンボルに対応する C# 型キーワードの選択</summary>
    /// <param name="type">キーワードを選ぶ型シンボル</param>
    /// <returns>record の形態を保った型キーワード</returns>
    private static string TypeKeyword(INamedTypeSymbol type)
    {
        if (type.IsRecord)
        {
            return type.TypeKind == TypeKind.Struct
                ? "record struct"
                : "record";
        }

        return type.TypeKind == TypeKind.Struct ? "struct" : "class";
    }

    /// <summary>型引数を宣言順の構文へ復元する処理</summary>
    /// <param name="type">型引数を持つ型シンボル</param>
    /// <returns>山括弧を含む型引数列</returns>
    private static string TypeParameters(INamedTypeSymbol type) =>
        type.TypeParameters.Length == 0
            ? string.Empty
            : $"<{string.Join(
                ", ",
                type.TypeParameters.Select(parameter =>
                    EffectEnvironmentNames.EscapeIdentifier(
                        parameter.Name)))}>";
}
