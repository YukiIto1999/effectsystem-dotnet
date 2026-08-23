using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace EffectSystem.Analyzers.Generation.EffectEnvironment;

/// <summary>効果環境生成名の決定</summary>
internal static class EffectEnvironmentNames
{
    /// <summary>生成ソースでプロパティ型を曖昧なく表す表示形式</summary>
    internal static readonly SymbolDisplayFormat TypeDisplayFormat = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Included,
        typeQualificationStyle:
            SymbolDisplayTypeQualificationStyle
                .NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions:
            SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers |
            SymbolDisplayMiscellaneousOptions
                .IncludeNullableReferenceTypeModifier |
            SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

    /// <summary>C# 予約語と重なる識別子のエスケープ</summary>
    /// <param name="name">ソースへ書き込む識別子</param>
    /// <returns>必要に応じて逐語識別子にした名前</returns>
    internal static string EscapeIdentifier(string name) =>
        SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None
            ? name
            : $"@{name}";

    /// <summary>プロパティ名から重複しない構築引数名を作る処理</summary>
    /// <param name="propertyName">引数名の基になるプロパティ名</param>
    /// <param name="parameterNames">使用済みの引数名を保持する集合</param>
    /// <returns>使用済み集合へ登録した引数名</returns>
    internal static string CreateParameterName(
        string propertyName,
        HashSet<string> parameterNames)
    {
        var baseName =
            char.ToLowerInvariant(propertyName[0]) +
            propertyName.Substring(1);
        if (parameterNames.Add(baseName))
            return baseName;

        var suffix = 2;
        var candidate =
            baseName + suffix.ToString(CultureInfo.InvariantCulture);
        while (!parameterNames.Add(candidate))
        {
            suffix++;
            candidate =
                baseName + suffix.ToString(CultureInfo.InvariantCulture);
        }

        return candidate;
    }

    /// <summary>型の完全修飾名から生成ファイルの識別名を作る処理</summary>
    /// <param name="type">生成対象の型</param>
    /// <returns>Unicode の文字と数字を保持して他の文字をアンダースコアへ置き換えた識別名</returns>
    internal static string HintName(INamedTypeSymbol type)
    {
        var display =
            type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var builder = new StringBuilder(display.Length);
        foreach (var character in display)
        {
            builder.Append(
                char.IsLetterOrDigit(character) || character == '_'
                    ? character
                    : '_');
        }
        return builder.ToString();
    }
}
