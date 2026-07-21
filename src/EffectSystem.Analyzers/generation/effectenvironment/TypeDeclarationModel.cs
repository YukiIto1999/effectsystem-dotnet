using System;

namespace EffectSystem.Analyzers.Generation.EffectEnvironment;

/// <summary>生成ソースへ再現する型宣言の構成要素</summary>
/// <param name="Accessibility">型宣言のアクセシビリティ</param>
/// <param name="Modifiers">型宣言の修飾子</param>
/// <param name="Keyword">型宣言の種別を表すキーワード</param>
/// <param name="Name">型引数を含む宣言名</param>
internal sealed record TypeDeclarationModel(
    string Accessibility,
    string Modifiers,
    string Keyword,
    string Name)
{
    /// <summary>生成ソースへ書き込む型宣言ヘッダー</summary>
    internal string Header =>
        $"{Accessibility} {Modifiers} {Keyword} {Name}";

    /// <summary>コンストラクター宣言に使う型の単純名</summary>
    internal string SimpleName
    {
        get
        {
            var generic = Name.IndexOf('<');
            return generic < 0 ? Name : Name.Substring(0, generic);
        }
    }
}
