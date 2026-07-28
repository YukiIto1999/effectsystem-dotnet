using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.AnalyzerScope;
using static EffectSystem.Analyzers.Facts.EffectDelegateFacts;
using static EffectSystem.Analyzers.Facts.RequirementType.RequirementTypeFacts;

namespace EffectSystem.Analyzers.Facts;

/// <summary>依存関係を提供する値を保持する宣言かを判定する</summary>
internal static class CapabilityMaterialFacts
{
    /// <summary>能力宣言として検査する pattern local の抽出</summary>
    /// <param name="operation">変数宣言を含み得る pattern operation</param>
    /// <returns>pattern が宣言するローカル変数または null</returns>
    internal static ILocalSymbol? DeclaredPatternLocal(IOperation operation) =>
        operation switch
        {
            IDeclarationPatternOperation
                {
                    DeclaredSymbol: ILocalSymbol declared,
                } => declared,
            IRecursivePatternOperation
                {
                    DeclaredSymbol: ILocalSymbol declared,
                } => declared,
            _ => null,
        };

    /// <summary>依存関係を提供する値を保持してもよい宣言かを判定する</summary>
    /// <param name="symbol">能力を保持する宣言シンボル</param>
    /// <param name="materialType">宣言に現れる、依存関係を提供する値の型</param>
    /// <param name="classifier">compilation 固有の契約 classifier</param>
    /// <returns>規律上許可された宣言なら true</returns>
    internal static bool IsSanctionedCapabilityMaterial(
        ISymbol symbol,
        ITypeSymbol materialType,
        RequirementType.InterfaceContractClassifier classifier)
    {
        if (ContainsEffectShapedDelegate(materialType))
            return IsEffectSystemDefinitionSymbol(symbol);

        return IsCapabilityContract(materialType, classifier) &&
            IsSanctionedCapabilityMaterialContainer(symbol);
    }

    /// <summary>依存関係を提供する値の保持を許可する型かを判定する</summary>
    /// <param name="symbol">保持場所を表す宣言シンボル</param>
    /// <returns>許可された宣言コンテナなら true</returns>
    internal static bool IsSanctionedCapabilityMaterialContainer(
        ISymbol symbol)
    {
        var containingType = symbol.ContainingType;
        if (containingType is null)
            return true;
        if (containingType.TypeKind != TypeKind.Interface)
            return false;
        if (symbol is ILocalSymbol)
            return false;
        if (symbol is IParameterSymbol
            {
                ContainingSymbol: IMethodSymbol
                {
                    MethodKind:
                        MethodKind.LocalFunction or
                        MethodKind.AnonymousFunction,
                },
            })
        {
            return false;
        }

        return true;
    }
}
