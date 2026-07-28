using System.Collections.Generic;
using EffectSystem.Analyzers.Facts.LocalValueFlow;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.EffectCallbackProvenanceFacts;
using static EffectSystem.Analyzers.Facts.EffectOperationFacts;
using static EffectSystem.Analyzers.Facts.StorageMutability.StorageMutabilityFacts;

namespace EffectSystem.Analyzers.Diagnostics.CapturedRequirementBypass;

/// <summary>Effect コールバック由来値の追跡器</summary>
/// <param name="scope">由来値を探索する操作範囲</param>
/// <param name="scopeMethod">本体解析中のメソッド</param>
internal sealed class EffectDerivedValueProvenance(
    IOperation scope,
    IMethodSymbol? scopeMethod)
{
    /// <summary>parameter が追跡中メソッドの仮引数かの判定</summary>
    /// <param name="parameter">由来を調べる parameter</param>
    /// <returns>追跡中メソッドの仮引数なら true</returns>
    internal bool IsScopeMethodParameter(IParameterSymbol parameter) =>
        scopeMethod is not null &&
        SymbolEqualityComparer.Default.Equals(
            parameter.ContainingSymbol,
            scopeMethod);

    /// <summary>parameter が Effect コールバックから供給されたかの判定</summary>
    /// <param name="parameter">由来を調べる parameter</param>
    /// <returns>Effect 由来なら true</returns>
    internal bool IsEffectDerivedParameter(IParameterSymbol parameter)
    {
        if (IsScopeMethodParameter(parameter))
            return true;

        if (scope is IAnonymousFunctionOperation scopeFunction &&
            ContainsParameter(scopeFunction, parameter))
        {
            return IsEffectDerivedCallbackParameter(scopeFunction);
        }

        for (IOperation? operation = scope.Parent;
             operation is not null;
             operation = operation.Parent)
        {
            if (operation is not IAnonymousFunctionOperation outer ||
                !ContainsParameter(outer, parameter))
            {
                continue;
            }

            return IsEffectDerivedCallbackParameter(outer);
        }

        return false;
    }

    /// <summary>local の定義元に対する由来判定</summary>
    /// <param name="local">由来を調べる local symbol</param>
    /// <param name="visited">循環を防ぐ訪問済み local 集合</param>
    /// <returns>Effect 由来なら true</returns>
    internal bool IsEffectDerivedLocal(
        ILocalSymbol local,
        HashSet<ILocalSymbol> visited)
    {
        if (!visited.Add(local))
            return false;

        if (local.DeclaringSyntaxReferences.Length > 0)
        {
            var finder = new LocalDeclarationFinder(local);
            finder.Visit(RootOf(scope));
            if (finder.Match is { Initializer.Value: { } value } &&
                IsEffectDerivedValue(value, visited))
            {
                return true;
            }

            var patternFinder = new LocalPatternDefinitionFinder(
                local,
                scope.Syntax.Span.End);
            patternFinder.Visit(RootOf(scope));
            if (patternFinder.Match is { Value: { } patternValue } &&
                IsEffectDerivedValue(patternValue, visited))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>operation が Effect 由来値から派生したかの再帰判定</summary>
    /// <param name="operation">由来を調べる operation</param>
    /// <param name="visited">循環を防ぐ訪問済み local 集合</param>
    /// <returns>Effect 由来なら true</returns>
    internal bool IsEffectDerivedValue(
        IOperation operation,
        HashSet<ILocalSymbol> visited)
    {
        while (operation is IConversionOperation conversion)
            operation = conversion.Operand;

        return operation switch
        {
            IParameterReferenceOperation parameter =>
                IsEffectDerivedParameter(parameter.Parameter),
            ILocalReferenceOperation local =>
                IsEffectDerivedLocal(local.Local, visited),
            IPropertyReferenceOperation property
                when property.Instance is not null =>
                    IsEffectDerivedValue(property.Instance, visited),
            IFieldReferenceOperation field
                when field.Instance is not null =>
                    IsEffectDerivedValue(field.Instance, visited),
            IInvocationOperation invocation
                when invocation.Instance is not null =>
                    IsEffectDerivedValue(invocation.Instance, visited),
            _ => false,
        };
    }
}
