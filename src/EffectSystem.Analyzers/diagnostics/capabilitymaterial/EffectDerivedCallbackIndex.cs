using System.Collections.Concurrent;
using System.Collections.Generic;
using EffectSystem.Analyzers.Facts;
using EffectSystem.Analyzers.Facts.RequirementType;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.EffectCallbackProvenanceFacts;
using static EffectSystem.Analyzers.Facts.EffectOperationFacts;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;
using static EffectSystem.Analyzers.Facts.MethodBodyIndex;

namespace EffectSystem.Analyzers.Diagnostics.CapabilityMaterial;

/// <summary>Effect 由来 callback method の索引</summary>
/// <param name="classifier">compilation 固有の契約 classifier</param>
internal sealed class EffectDerivedCallbackIndex(InterfaceContractClassifier classifier)
{
    /// <summary>Effect 由来 callback method の集合</summary>
    private readonly ConcurrentDictionary<IMethodSymbol, byte> _methods = new(
        SymbolEqualityComparer.Default
    );

    /// <summary>匿名関数 callback method の記録</summary>
    /// <param name="context">匿名関数 operation の解析文脈</param>
    internal void RecordAnonymousFunction(OperationAnalysisContext context)
    {
        var function = (IAnonymousFunctionOperation)context.Operation;
        if (
            AssociatedInvocation(function) is not null
            && IsEffectDerivedCallbackParameter(function)
        )
        {
            _methods.TryAdd(MethodBodyKey(function.Symbol), 0);
        }
    }

    /// <summary>method reference callback method の記録</summary>
    /// <param name="context">method reference operation の解析文脈</param>
    internal void RecordMethodReference(OperationAnalysisContext context)
    {
        var reference = (IMethodReferenceOperation)context.Operation;
        var invocation = AssociatedInvocation(reference);
        if (
            invocation is not null
            && (
                IsEffectAccessInvocation(invocation)
                || (
                    IsEffectBindCallback(reference, invocation)
                    && !IsNoRequirementsEffect(invocation.Instance?.Type)
                )
            )
        )
        {
            _methods.TryAdd(MethodBodyKey(reference.Method), 0);
        }
    }

    /// <summary>Effect 由来 parameter の判定</summary>
    /// <param name="parameter">判定する parameter symbol</param>
    /// <returns>Effect 由来なら true</returns>
    internal bool IsEffectDerivedParameter(IParameterSymbol parameter) =>
        EffectDerivedMaterialFacts.IsEffectDerivedParameter(parameter, _methods);

    /// <summary>Effect 由来値の判定</summary>
    /// <param name="operation">判定する operation</param>
    /// <param name="declaredType">宣言された、依存関係を提供する値の型</param>
    /// <param name="requireCompatibleSource">由来型へ互換性を求める真偽</param>
    /// <param name="visited">探索済み local の集合</param>
    /// <returns>Effect 由来なら true</returns>
    internal bool IsEffectDerivedValue(
        IOperation operation,
        ITypeSymbol declaredType,
        bool requireCompatibleSource,
        HashSet<ILocalSymbol> visited
    ) =>
        EffectDerivedMaterialFacts.IsEffectDerivedValue(
            operation,
            declaredType,
            requireCompatibleSource,
            visited,
            _methods,
            classifier
        );
}
