using System.Collections.Generic;

namespace EffectSystem.Analyzers.Generation.EffectEnvironment;

/// <summary>効果環境のソース生成に必要な宣言モデル</summary>
/// <param name="Namespace">効果環境を宣言する名前空間</param>
/// <param name="Containers">効果環境を囲む型の宣言列</param>
/// <param name="Environment">生成対象となる効果環境の宣言</param>
/// <param name="Properties">要求能力から導いたプロパティ列</param>
/// <param name="HintName">生成ソースを識別する名前</param>
internal sealed record EnvironmentModel(
    string? Namespace,
    IReadOnlyList<TypeDeclarationModel> Containers,
    TypeDeclarationModel Environment,
    IReadOnlyList<EnvironmentProperty> Properties,
    string HintName
);
