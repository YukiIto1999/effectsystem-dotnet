using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using EffectSystem.Analyzers.Facts.RequirementType;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.EffectOperationFacts;
using static EffectSystem.Analyzers.Facts.MethodBodyIndex;

namespace EffectSystem.Analyzers.Diagnostics.CapturedRequirementBypass;

/// <summary>要求能力迂回候補の本体閉包</summary>
/// <param name="rule">要求能力迂回診断の記述子</param>
/// <param name="classifier">compilation 固有の契約 classifier</param>
internal sealed class RequirementBypassBodyClosure(
    DiagnosticDescriptor rule,
    InterfaceContractClassifier classifier)
{
    /// <summary>本体走査を要求されたメソッド集合</summary>
    private readonly ConcurrentDictionary<IMethodSymbol, byte> _candidates =
        new(SymbolEqualityComparer.Default);

    /// <summary>同一 compilation から収集したメソッド本体索引</summary>
    internal ConcurrentDictionary<IMethodSymbol, RecordedMethodBody>
        MethodBodies { get; } = new(SymbolEqualityComparer.Default);

    /// <summary>同一 compilation の interface 契約 classifier</summary>
    internal InterfaceContractClassifier Classifier => classifier;

    /// <summary>operation block からのメソッド本体記録</summary>
    /// <param name="context">operation block の解析文脈</param>
    internal void RecordMethodBody(OperationBlockAnalysisContext context) =>
        EffectSystem.Analyzers.Facts.MethodBodyIndex.RecordMethodBody(
            context,
            MethodBodies);

    /// <summary>閉包解析へ含めるメソッド本体の登録</summary>
    /// <param name="method">追跡するメソッド</param>
    internal void VisitMethodBody(IMethodSymbol method) =>
        _candidates.TryAdd(MethodBodyKey(method), 0);

    /// <summary>local function の method group が捕捉する依存の解析</summary>
    /// <param name="reference">local function の参照 operation</param>
    /// <param name="root">宣言を探索する operation ルート</param>
    /// <param name="report">捕捉依存を報告する処理</param>
    internal void AnalyzeLocalFunctionReference(
        IMethodReferenceOperation reference,
        IOperation root,
        Action<IOperation, ISymbol> report)
    {
        var finder = new LocalFunctionFinder(reference.Method);
        finder.Visit(root);
        if (finder.Match is not { } localFunction)
            return;

        new CapturedInterfaceWalker(
            localFunction,
            report,
            classifier,
            visitMethodBody: VisitMethodBody)
            .Visit(localFunction.Body);
    }

    /// <summary>通常メソッド参照に潜む捕捉依存の追跡</summary>
    /// <param name="reference">通常メソッドの参照 operation</param>
    /// <param name="report">捕捉依存を報告する処理</param>
    internal void AnalyzeOrdinaryMethodReference(
        IMethodReferenceOperation reference,
        Action<IOperation, ISymbol> report)
    {
        new CapturedInterfaceWalker(
            reference,
            report,
            classifier)
            .Visit(reference.Instance);

        if (reference.Method.MethodKind == MethodKind.Ordinary)
            VisitMethodBody(reference.Method);
    }

    /// <summary>参照先本体の推移閉包に対する迂回診断</summary>
    /// <param name="context">compilation 終了時の解析文脈</param>
    internal void ReportDiagnostics(CompilationAnalysisContext context)
    {
        var visited =
            new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        foreach (var method in _candidates.Keys)
            Analyze(method);

        void Analyze(IMethodSymbol method)
        {
            var key = MethodBodyKey(method);
            if (!visited.Add(key) ||
                !MethodBodies.TryGetValue(key, out var methodBody))
            {
                return;
            }

            Action<IOperation, ISymbol> report = (operation, symbol) =>
                context.ReportDiagnostic(Diagnostic.Create(
                    rule,
                    operation.Syntax.GetLocation(),
                    symbol.Name));
            var reported =
                new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            foreach (var operation in methodBody.OperationBlocks.Select(
                operationBlock => operationBlock.Operation))
            {
                new CapturedInterfaceWalker(
                    operation,
                    report,
                    classifier,
                    methodBody.Method,
                    reported,
                    Analyze)
                    .Visit(operation);
            }
        }
    }
}
