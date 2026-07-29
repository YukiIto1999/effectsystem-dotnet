using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.AnalyzerScope;
using static EffectSystem.Analyzers.Facts.EffectOperationFacts;
using static EffectSystem.Analyzers.Facts.LocalValueFlow.LocalValueFlowFacts;

namespace EffectSystem.Analyzers.Diagnostics.CapturedRequirementBypass;

/// <summary>要求能力迂回候補となる操作入口の解析</summary>
/// <param name="rule">要求能力迂回診断の記述子</param>
/// <param name="bodyClosure">参照先本体の閉包解析</param>
/// <param name="worklist">delegate 値候補の不動点解析</param>
internal sealed class RequirementBypassOperationAnalysis(
    DiagnosticDescriptor rule,
    RequirementBypassBodyClosure bodyClosure,
    DelegateBypassWorklist worklist)
{
    /// <summary>呼出し引数に渡された delegate 値の解析器</summary>
    private readonly DelegateArgumentAnalysis _delegateArguments =
        new(rule, bodyClosure, worklist);

    /// <summary>Effect 構築コールバック内の捕捉依存検査</summary>
    /// <param name="context">anonymous function operation の解析文脈</param>
    internal void AnalyzeAnonymousFunction(OperationAnalysisContext context)
    {
        var function = (IAnonymousFunctionOperation)context.Operation;
        var invocation = AssociatedInvocation(function);
        if (invocation is null ||
            !IsPureCore(NamespaceOf(context)) ||
            !CreatesRequirementBypassCandidate(invocation))
        {
            return;
        }

        var walker = new CapturedInterfaceWalker(
            function,
            (operation, symbol) =>
                context.ReportDiagnostic(Diagnostic.Create(
                    rule,
                    operation.Syntax.GetLocation(),
                    symbol.Name)),
            bodyClosure.Classifier,
            visitMethodBody: bodyClosure.VisitMethodBody);
        walker.Visit(function.Body);
    }

    /// <summary>迂回候補呼出しに渡された delegate 値の解析</summary>
    /// <param name="context">invocation operation の解析文脈</param>
    internal void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (!IsPureCore(NamespaceOf(context)) ||
            !CreatesRequirementBypassCandidate(invocation))
        {
            return;
        }

        _delegateArguments.Analyze(invocation, context);
    }

    /// <summary>Effect コールバックに渡された method group の解析</summary>
    /// <param name="context">method reference operation の解析文脈</param>
    internal void AnalyzeMethodReference(OperationAnalysisContext context)
    {
        var reference = (IMethodReferenceOperation)context.Operation;
        var invocation = AssociatedInvocation(reference);
        if (!IsPureCore(NamespaceOf(context)) ||
            invocation is null ||
            !CreatesRequirementBypassCandidate(invocation) ||
            IsInsideRequirementBypassLambda(reference))
        {
            return;
        }

        Action<IOperation, ISymbol> report = (operation, symbol) =>
            context.ReportDiagnostic(Diagnostic.Create(
                rule,
                operation.Syntax.GetLocation(),
                symbol.Name));
        if (reference.Method.MethodKind == MethodKind.LocalFunction)
        {
            bodyClosure.AnalyzeLocalFunctionReference(
                reference,
                RootOf(reference),
                report);
            return;
        }

        bodyClosure.AnalyzeOrdinaryMethodReference(reference, report);
    }

}
