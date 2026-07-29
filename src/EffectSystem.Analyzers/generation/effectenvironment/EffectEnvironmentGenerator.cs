using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EffectSystem.Analyzers.Generation.EffectEnvironment;

/// <summary><c>EffectEnvironment</c> 属性を付けた型に、依存関係を受け取るコンストラクターとプロパティを生成する</summary>
/// <remarks>対象型が実装する <c>IRequire*</c> インターフェースの読み取り専用プロパティを収集し、同名のプロパティとコンストラクター引数を生成する</remarks>
[Generator]
public sealed class EffectEnvironmentGenerator : IIncrementalGenerator
{
    /// <summary><c>EffectEnvironment</c> 属性を持つ型を検索し、ソースを生成する増分処理を登録する</summary>
    /// <param name="context">増分処理を登録するコンテキスト</param>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var descriptions = context.SyntaxProvider.ForAttributeWithMetadataName(
            EffectEnvironmentDescriptionBuilder.AttributeMetadataName,
            predicate: static (node, _) => node is TypeDeclarationSyntax,
            transform: static (attributeContext, cancellationToken) =>
                EffectEnvironmentDescriptionBuilder.Describe(
                    attributeContext,
                    cancellationToken));

        context.RegisterSourceOutput(
            descriptions.Where(static description => description is not null),
            static (production, description) =>
                EffectEnvironmentSourceEmitter.Produce(
                    production,
                    description!));
    }
}
