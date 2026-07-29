using System;
using System.Collections.Generic;
using EffectSystem.Analyzers.Facts.RequirementType;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.MethodBodyIndex;
using static EffectSystem.Analyzers.Facts.RequirementType.RequirementTypeFacts;

namespace EffectSystem.Analyzers.Diagnostics.CapturedRequirementBypass;

/// <summary>閉包が捕捉した依存インターフェースの走査器</summary>
/// <param name="scope">捕捉判定の構文範囲</param>
/// <param name="report">捕捉依存を報告する処理</param>
/// <param name="classifier">compilation 固有の契約 classifier</param>
/// <param name="scopeMethod">本体解析中のメソッド</param>
/// <param name="reported">報告済みシンボル集合</param>
/// <param name="visitMethodBody">参照先本体を追跡する処理</param>
internal sealed class CapturedInterfaceWalker(
    IOperation scope,
    Action<IOperation, ISymbol> report,
    InterfaceContractClassifier classifier,
    IMethodSymbol? scopeMethod = null,
    HashSet<ISymbol>? reported = null,
    Action<IMethodSymbol>? visitMethodBody = null) : OperationWalker
{
    /// <summary>同じ捕捉依存の重複診断を防ぐ symbol 集合</summary>
    private readonly HashSet<ISymbol> _reported =
        reported ??
        new HashSet<ISymbol>(SymbolEqualityComparer.Default);

    /// <summary>依存値が Effect コールバックから届いたかを判定する追跡器</summary>
    private readonly EffectDerivedValueProvenance _provenance =
        new(scope, scopeMethod);

    /// <summary>閉包外から届く parameter 依存の検査</summary>
    /// <param name="operation">parameter reference operation</param>
    public override void VisitParameterReference(
        IParameterReferenceOperation operation)
    {
        if (IsCapabilityContract(
                operation.Parameter.Type,
                classifier) &&
            !_provenance.IsScopeMethodParameter(operation.Parameter) &&
            !IsDeclaredWithinScope(operation.Parameter) &&
            !_provenance.IsEffectDerivedParameter(operation.Parameter))
        {
            Report(operation, operation.Parameter);
        }
    }

    /// <summary>field に保持された依存の検査</summary>
    /// <param name="operation">field reference operation</param>
    public override void VisitFieldReference(IFieldReferenceOperation operation)
    {
        if (IsCapabilityContract(
            operation.Field.Type,
            classifier))
            Report(operation, operation.Field);
        base.VisitFieldReference(operation);
    }

    /// <summary>property 参照に潜む捕捉依存の追跡</summary>
    /// <param name="operation">property reference operation</param>
    public override void VisitPropertyReference(
        IPropertyReferenceOperation operation)
    {
        var isDependencyProperty =
            IsCapabilityContract(
                operation.Property.Type,
                classifier);
        if (isDependencyProperty &&
            (operation.Instance?.Type is not { } instanceType ||
             !IsCapabilityContract(instanceType, classifier)) &&
            !_provenance.IsEffectDerivedValue(
                operation,
                new HashSet<ILocalSymbol>(
                    SymbolEqualityComparer.Default)))
        {
            Report(operation, operation.Property);
        }

        base.VisitPropertyReference(operation);
        if (!isDependencyProperty &&
            operation.Property.GetMethod is { } getter)
        {
            visitMethodBody?.Invoke(getter);
        }
    }

    /// <summary>呼出し先にある追跡可能な本体の登録</summary>
    /// <param name="operation">invocation operation</param>
    public override void VisitInvocation(IInvocationOperation operation)
    {
        base.VisitInvocation(operation);
        if (IsMethodGroupBodyKind(operation.TargetMethod.MethodKind))
            visitMethodBody?.Invoke(operation.TargetMethod);
    }

    /// <summary>本体索引使用時の local function 重複走査抑止</summary>
    /// <param name="operation">local function operation</param>
    public override void VisitLocalFunction(ILocalFunctionOperation operation)
    {
        if (visitMethodBody is null)
            base.VisitLocalFunction(operation);
    }

    /// <summary>閉包外から届く local 依存の検査</summary>
    /// <param name="operation">local reference operation</param>
    public override void VisitLocalReference(ILocalReferenceOperation operation)
    {
        if (IsCapabilityContract(
                operation.Local.Type,
                classifier) &&
            !IsDeclaredWithinScope(operation.Local) &&
            !_provenance.IsEffectDerivedLocal(
                operation.Local,
                new HashSet<ILocalSymbol>(
                    SymbolEqualityComparer.Default)))
        {
            Report(operation, operation.Local);
        }
    }

    /// <summary>初出の捕捉依存に対する診断通知</summary>
    /// <param name="operation">依存を参照した operation</param>
    /// <param name="symbol">捕捉された依存 symbol</param>
    private void Report(IOperation operation, ISymbol symbol)
    {
        if (_reported.Add(symbol))
            report(operation, symbol);
    }

    /// <summary>symbol が解析対象の閉包内で宣言されたかの判定</summary>
    /// <param name="symbol">宣言位置を調べる symbol</param>
    /// <returns>閉包内の宣言なら true</returns>
    private bool IsDeclaredWithinScope(ISymbol symbol)
    {
        foreach (var syntax in symbol.DeclaringSyntaxReferences)
        {
            if (syntax.SyntaxTree == scope.Syntax.SyntaxTree &&
                scope.Syntax.Span.Contains(syntax.Span))
            {
                return true;
            }
        }

        return false;
    }
}
