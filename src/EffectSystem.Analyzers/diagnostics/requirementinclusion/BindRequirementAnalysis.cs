using System.Collections.Concurrent;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.EffectDelegateFacts;
using static EffectSystem.Analyzers.Facts.EffectOperationFacts;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;
using static EffectSystem.Analyzers.Facts.MethodBodyIndex;

namespace EffectSystem.Analyzers.Diagnostics.RequirementInclusion;

/// <summary>Bind 系要求能力型消去の不動点解析</summary>
/// <param name="rule">宣言していない依存関係の使用に対する診断規則</param>
internal sealed class BindRequirementAnalysis(DiagnosticDescriptor rule)
{
    /// <summary>同一 compilation から収集したメソッド本体索引</summary>
    private readonly ConcurrentDictionary<IMethodSymbol, RecordedMethodBody> _methodBodies = new(
        SymbolEqualityComparer.Default
    );

    /// <summary>要求型消去を調べる参照先メソッド集合</summary>
    private readonly ConcurrentDictionary<IMethodSymbol, byte> _candidates = new(
        SymbolEqualityComparer.Default
    );

    /// <summary>Bind callback の返却値にある要求型消去検査</summary>
    /// <param name="context">anonymous function operation の解析文脈</param>
    internal void AnalyzeAnonymousFunction(OperationAnalysisContext context)
    {
        var function = (IAnonymousFunctionOperation)context.Operation;
        var invocation = AssociatedInvocation(function);
        if (invocation is null)
            return;
        var controlFlowGraph = context.GetControlFlowGraph();
        if (
            IsEffectBindCallback(function, invocation)
            && TryGetEffectRequirements(invocation.Instance?.Type, out var outerRequirements)
        )
        {
            var walker = new RuntimeErasingEffectReturnWalker(
                controlFlowGraph,
                outerRequirements,
                (operation, innerRequirements) =>
                    context.ReportDiagnostic(
                        Diagnostic.Create(
                            rule,
                            operation.Syntax.GetLocation(),
                            innerRequirements.ToDisplayString(
                                SymbolDisplayFormat.MinimallyQualifiedFormat
                            ),
                            outerRequirements.ToDisplayString(
                                SymbolDisplayFormat.MinimallyQualifiedFormat
                            )
                        )
                    ),
                method => _candidates.TryAdd(MethodBodyKey(method), 0)
            );
            walker.Visit(function.Body);
        }
    }

    /// <summary>Bind callback に使われた method group の追跡登録</summary>
    /// <param name="context">method reference operation の解析文脈</param>
    internal void AnalyzeMethodReference(OperationAnalysisContext context)
    {
        var reference = (IMethodReferenceOperation)context.Operation;
        var invocation = AssociatedInvocation(reference);
        if (
            invocation is not null
            && IsMethodGroupBodyKind(reference.Method.MethodKind)
            && IsEffectBindCallback(reference, invocation)
        )
        {
            _candidates.TryAdd(MethodBodyKey(reference.Method), 0);
        }
    }

    /// <summary>operation block からのメソッド本体記録</summary>
    /// <param name="context">operation block の解析文脈</param>
    internal void RecordMethodBody(OperationBlockAnalysisContext context) =>
        EffectSystem.Analyzers.Facts.MethodBodyIndex.RecordMethodBody(context, _methodBodies);

    /// <summary>参照先本体の推移閉包に対する要求型消去診断</summary>
    /// <param name="context">compilation 終了時の解析文脈</param>
    internal void ReportDiagnostics(CompilationAnalysisContext context)
    {
        var visited = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        foreach (var method in _candidates.Keys)
            Analyze(method);

        void Analyze(IMethodSymbol method)
        {
            var key = MethodBodyKey(method);
            if (
                !visited.Add(key)
                || !_methodBodies.TryGetValue(key, out var methodBody)
                || !TryGetEffectRequirements(
                    methodBody.Method.ReturnType,
                    out var outerRequirements
                )
            )
            {
                return;
            }

            foreach (var operationBlock in methodBody.OperationBlocks)
            {
                var walker = new RuntimeErasingEffectReturnWalker(
                    operationBlock.ControlFlowGraph,
                    outerRequirements,
                    (operation, innerRequirements) =>
                        context.ReportDiagnostic(
                            Diagnostic.Create(
                                rule,
                                operation.Syntax.GetLocation(),
                                innerRequirements.ToDisplayString(
                                    SymbolDisplayFormat.MinimallyQualifiedFormat
                                ),
                                outerRequirements.ToDisplayString(
                                    SymbolDisplayFormat.MinimallyQualifiedFormat
                                )
                            )
                        ),
                    Analyze
                );
                walker.Visit(operationBlock.Operation);
            }
        }
    }
}
