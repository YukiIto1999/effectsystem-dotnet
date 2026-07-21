using EffectSystem.Analyzers.Generation.EffectEnvironment;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EffectSystem.Analyzers.Generation;

/// <summary>要求能力の property から環境の構築と実装を生成する companion</summary>
[Generator]
public sealed class EffectEnvironmentGenerator : IIncrementalGenerator
{
    /// <summary>効果環境を生成する増分処理の登録</summary>
    /// <param name="context">増分処理を登録する文脈</param>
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
