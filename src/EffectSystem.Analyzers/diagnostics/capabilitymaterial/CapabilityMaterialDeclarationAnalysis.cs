using System.Collections.Concurrent;
using EffectSystem.Analyzers.Facts;
using EffectSystem.Analyzers.Facts.RequirementType;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.AnalyzerScope;
using static EffectSystem.Analyzers.Facts.CapabilityMaterialFacts;
using static EffectSystem.Analyzers.Facts.EffectDelegateFacts;
using static EffectSystem.Analyzers.Facts.StorageMutability.StorageMutabilityFacts;

namespace EffectSystem.Analyzers.Diagnostics.CapabilityMaterial;

/// <summary>依存関係を提供する値のフィールド、プロパティ、パラメーター、ローカル変数の解析</summary>
/// <param name="candidates">宣言候補の追加先</param>
/// <param name="classifier">compilation 固有の契約 classifier</param>
internal sealed class CapabilityMaterialDeclarationAnalysis(
    ConcurrentQueue<CapabilityMaterialCandidate> candidates,
    InterfaceContractClassifier classifier
)
{
    /// <summary>symbol 宣言候補の記録</summary>
    /// <param name="context">symbol の解析文脈</param>
    internal void RecordSymbol(SymbolAnalysisContext context)
    {
        if (context.Symbol.IsImplicitlyDeclared || !IsPureCore(NamespaceOf(context.Symbol)))
        {
            return;
        }

        ITypeSymbol type;
        string declarationKind;
        switch (context.Symbol)
        {
            case IFieldSymbol field:
                type = field.Type;
                declarationKind = "field";
                break;
            case IPropertySymbol property when IsAutoProperty(property, context.CancellationToken):
                type = property.Type;
                declarationKind = "auto-property";
                break;
            case IParameterSymbol parameter:
                type = parameter.Type;
                declarationKind = "parameter";
                break;
            default:
                return;
        }

        if (
            !IsCapabilityMaterialType(type, classifier)
            || IsSanctionedCapabilityMaterial(context.Symbol, type, classifier)
        )
        {
            return;
        }

        foreach (var location in context.Symbol.Locations)
        {
            if (!location.IsInSource)
                continue;

            candidates.Enqueue(
                new CapabilityMaterialCandidate(
                    context.Symbol,
                    type,
                    location,
                    declarationKind,
                    Initializer: null
                )
            );
            return;
        }
    }

    /// <summary>local 宣言候補の記録</summary>
    /// <param name="context">variable declarator operation の解析文脈</param>
    internal void RecordLocal(OperationAnalysisContext context)
    {
        var operation = (IVariableDeclaratorOperation)context.Operation;
        var local = operation.Symbol;
        if (
            !IsPureCore(NamespaceOf(context))
            || !IsCapabilityMaterialType(local.Type, classifier)
            || IsSanctionedCapabilityMaterial(local, local.Type, classifier)
        )
        {
            return;
        }

        candidates.Enqueue(
            new CapabilityMaterialCandidate(
                local,
                local.Type,
                local.Locations.FirstOrDefault(candidate => candidate.IsInSource)
                    ?? operation.Syntax.GetLocation(),
                "local",
                operation.Initializer?.Value ?? EnclosingForEachCollection(operation)
            )
        );
    }

    /// <summary>function parameter 宣言候補の記録</summary>
    /// <remarks>資源の範囲を開く形の <c>AcquireRelease</c> の解放と使用が受ける資源の引数は記録しない</remarks>
    /// <param name="context">function operation の解析文脈</param>
    internal void RecordFunctionParameters(OperationAnalysisContext context)
    {
        if (!IsPureCore(NamespaceOf(context)))
            return;

        var parameters = context.Operation switch
        {
            IAnonymousFunctionOperation function => function.Symbol.Parameters,
            ILocalFunctionOperation function => function.Symbol.Parameters,
            _ => [],
        };
        foreach (var parameter in parameters)
        {
            if (
                !IsCapabilityMaterialType(parameter.Type, classifier)
                || IsSanctionedCapabilityMaterial(parameter, parameter.Type, classifier)
                || (
                    context.Operation is IAnonymousFunctionOperation anonymous
                    && ScopedResourceFacts.IsScopedResourceParameter(anonymous, parameter)
                )
            )
            {
                continue;
            }

            var location =
                parameter.Locations.FirstOrDefault(candidate => candidate.IsInSource)
                ?? context.Operation.Syntax.GetLocation();
            candidates.Enqueue(
                new CapabilityMaterialCandidate(
                    parameter,
                    parameter.Type,
                    location,
                    "parameter",
                    Initializer: null
                )
            );
        }
    }

    /// <summary>foreach collection の解決</summary>
    /// <param name="declarator">foreach local の declarator</param>
    /// <returns>囲む foreach の collection</returns>
    private static IOperation? EnclosingForEachCollection(IVariableDeclaratorOperation declarator)
    {
        for (IOperation? current = declarator.Parent; current is not null; current = current.Parent)
        {
            if (current is IForEachLoopOperation loop)
                return loop.Collection;
        }

        return null;
    }
}
