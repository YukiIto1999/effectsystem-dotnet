using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.EffectOperationFacts;

namespace EffectSystem.Analyzers.Diagnostics.CapturedRequirementBypass;

/// <summary>delegate 引数値の要求能力迂回解析</summary>
/// <param name="rule">要求能力迂回診断の記述子</param>
/// <param name="bodyClosure">参照先本体の閉包解析</param>
/// <param name="worklist">delegate 値候補の不動点解析</param>
internal sealed class DelegateArgumentAnalysis(
    DiagnosticDescriptor rule,
    RequirementBypassBodyClosure bodyClosure,
    DelegateBypassWorklist worklist)
{
    /// <summary>呼出し引数から delegate 値の発生源をたどる解析</summary>
    /// <param name="invocation">引数を検査する呼出し</param>
    /// <param name="context">診断を追加する解析文脈</param>
    internal void Analyze(
        IInvocationOperation invocation,
        OperationAnalysisContext context)
    {
        Action<IOperation, ISymbol> report = (operation, symbol) =>
            context.ReportDiagnostic(Diagnostic.Create(
                rule,
                operation.Syntax.GetLocation(),
                symbol.Name));

        var visited = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var controlFlowGraph = context.GetControlFlowGraph();
        foreach (var argumentValue in invocation.Arguments.Select(
            argument => argument.Value))
        {
            if (argumentValue.Type?.TypeKind != TypeKind.Delegate)
                continue;

            IOperation directValue = argumentValue;
            while (directValue is
                IConversionOperation or
                IParenthesizedOperation or
                IDelegateCreationOperation)
            {
                directValue = directValue switch
                {
                    IConversionOperation conversion => conversion.Operand,
                    IParenthesizedOperation parenthesized =>
                        parenthesized.Operand,
                    IDelegateCreationOperation delegateCreation =>
                        delegateCreation.Target,
                    _ => directValue,
                };
            }
            if (directValue is
                IAnonymousFunctionOperation or
                IMethodReferenceOperation)
            {
                continue;
            }

            var resolver = new DelegateValueResolver(
                RootOf(invocation),
                controlFlowGraph,
                report,
                bodyClosure,
                worklist.RecordMemberCandidate,
                worklist.RecordDelegateValueBodyCandidate);
            resolver.Analyze(argumentValue, visited);
        }
    }
}
