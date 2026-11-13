using System.Collections.Concurrent;
using System.Collections.Generic;
using EffectSystem.Analyzers.Facts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using static EffectSystem.Analyzers.Facts.EffectOperationFacts;
using static EffectSystem.Analyzers.Facts.MethodBodyIndex;

namespace EffectSystem.Analyzers.Diagnostics.CapturedRequirementBypass;

/// <summary>delegate 迂回候補の不動点作業列</summary>
/// <param name="rule">要求能力迂回診断の記述子</param>
/// <param name="memberDefinitions">delegate メンバの全定義値索引</param>
/// <param name="bodyClosure">参照先本体の閉包解析</param>
internal sealed class DelegateBypassWorklist(
    DiagnosticDescriptor rule,
    DelegateMemberDefinitionIndex memberDefinitions,
    RequirementBypassBodyClosure bodyClosure)
{
    /// <summary>発生源を解決する delegate member 候補集合</summary>
    private readonly ConcurrentDictionary<ISymbol, byte> _memberCandidates =
        new(SymbolEqualityComparer.Default);

    /// <summary>返却値を解決する delegate 生成メソッド候補集合</summary>
    private readonly ConcurrentDictionary<IMethodSymbol, byte>
        _delegateValueBodyCandidates =
            new(SymbolEqualityComparer.Default);

    /// <summary>追跡対象となる delegate member の登録</summary>
    /// <param name="member">delegate 値を保持する member</param>
    internal void RecordMemberCandidate(ISymbol member) =>
        _memberCandidates.TryAdd(member, 0);

    /// <summary>delegate を返す本体の追跡候補登録</summary>
    /// <param name="method">返却値を調べるメソッド</param>
    internal void RecordDelegateValueBodyCandidate(IMethodSymbol method) =>
        _delegateValueBodyCandidates.TryAdd(MethodBodyKey(method), 0);

    /// <summary>候補の不動点解析による要求能力迂回診断</summary>
    /// <param name="context">compilation 終了時の解析文脈</param>
    internal void ReportDiagnostics(CompilationAnalysisContext context)
    {
        var pendingMembers = new Queue<ISymbol>(_memberCandidates.Keys);
        var pendingBodies =
            new Queue<IMethodSymbol>(_delegateValueBodyCandidates.Keys);
        var processedMembers =
            new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var processedBodies =
            new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        Action<IOperation, ISymbol> report =
            (operation, symbol) => Report(context, operation, symbol);
        while (pendingMembers.Count > 0 || pendingBodies.Count > 0)
        {
            ProcessMembers(
                pendingMembers,
                pendingBodies,
                processedMembers,
                report);

            if (pendingBodies.Count == 0)
                continue;

            ProcessBody(
                pendingMembers,
                pendingBodies,
                processedBodies,
                report);
        }
    }

    /// <summary>delegate member の全定義値を作業列へ展開する処理</summary>
    /// <param name="pendingMembers">未処理 member の作業列</param>
    /// <param name="pendingBodies">未処理メソッド本体の作業列</param>
    /// <param name="processedMembers">処理済み member 集合</param>
    /// <param name="report">捕捉依存を報告する処理</param>
    private void ProcessMembers(
        Queue<ISymbol> pendingMembers,
        Queue<IMethodSymbol> pendingBodies,
        HashSet<ISymbol> processedMembers,
        Action<IOperation, ISymbol> report)
    {
        while (pendingMembers.Count > 0)
        {
            var member = pendingMembers.Dequeue();
            if (!processedMembers.Add(member) ||
                !memberDefinitions.TryGetDefinitions(member, out var values))
            {
                continue;
            }

            foreach (var value in values)
            {
                var resolver = new DelegateValueResolver(
                    RootOf(value),
                    ContainingControlFlowGraph(
                        value,
                        bodyClosure.MethodBodies),
                    report,
                    bodyClosure,
                    pendingMembers.Enqueue,
                    method => pendingBodies.Enqueue(MethodBodyKey(method)));
                resolver.Analyze(
                    value,
                    new HashSet<ISymbol>(SymbolEqualityComparer.Default));
            }
        }
    }

    /// <summary>delegate を返すメソッド本体の返却値展開</summary>
    /// <param name="pendingMembers">未処理 member の作業列</param>
    /// <param name="pendingBodies">未処理メソッド本体の作業列</param>
    /// <param name="processedBodies">処理済みメソッド集合</param>
    /// <param name="report">捕捉依存を報告する処理</param>
    private void ProcessBody(
        Queue<ISymbol> pendingMembers,
        Queue<IMethodSymbol> pendingBodies,
        HashSet<IMethodSymbol> processedBodies,
        Action<IOperation, ISymbol> report)
    {
        var method = MethodBodyKey(pendingBodies.Dequeue());
        if (!processedBodies.Add(method) ||
            !bodyClosure.MethodBodies.TryGetValue(method, out var methodBody))
        {
            return;
        }

        foreach (var operationBlock in methodBody.OperationBlocks)
        {
            new DelegateReturnValueWalker(returnedValue =>
            {
                var resolver = new DelegateValueResolver(
                    operationBlock.Operation,
                    operationBlock.ControlFlowGraph,
                    report,
                    bodyClosure,
                    pendingMembers.Enqueue,
                    candidate => pendingBodies.Enqueue(
                        MethodBodyKey(candidate)));
                resolver.Analyze(
                    returnedValue,
                    new HashSet<ISymbol>(SymbolEqualityComparer.Default));
            }).Visit(operationBlock.Operation);
        }
    }

    /// <summary>捕捉依存の参照位置への診断追加</summary>
    /// <param name="context">診断を追加する解析文脈</param>
    /// <param name="operation">依存を参照した operation</param>
    /// <param name="symbol">捕捉された依存 symbol</param>
    private void Report(
        CompilationAnalysisContext context,
        IOperation operation,
        ISymbol symbol) =>
        context.ReportDiagnostic(Diagnostic.Create(
            rule,
            operation.Syntax.GetLocation(),
            symbol.Name));
}
