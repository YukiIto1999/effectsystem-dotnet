using System.Collections.Concurrent;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;
using static EffectSystem.Analyzers.Facts.MethodBodyIndex;

namespace EffectSystem.Analyzers.Diagnostics.UnconstructedEffect;

/// <summary>ジェネリック既定値使用の収集解析</summary>
/// <param name="rule">未構築 Effect 診断の記述子</param>
/// <param name="initialization">constructor による初期化の compilation 内の判定</param>
internal sealed class GenericDefaultUseAnalysis(
    DiagnosticDescriptor rule,
    ConstructorInitialization initialization
)
{
    /// <summary>同一 compilation から収集したメソッド本体索引</summary>
    private readonly ConcurrentDictionary<IMethodSymbol, RecordedMethodBody> _methodBodies = new(
        SymbolEqualityComparer.Default
    );

    /// <summary>Effect として具体化された generic member の使用位置</summary>
    private readonly ConcurrentQueue<GenericDefaultUse> _uses = new();

    /// <summary>Effect を返す generic method 呼出しの記録</summary>
    /// <param name="context">invocation operation の解析文脈</param>
    internal void RecordInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (IsEffectType(invocation.Type))
        {
            _uses.Enqueue(
                new GenericDefaultUse(
                    MethodBodyKey(invocation.TargetMethod),
                    invocation.Syntax.GetLocation()
                )
            );
        }
    }

    /// <summary>Effect を返す generic property 参照の記録</summary>
    /// <param name="context">property reference operation の解析文脈</param>
    internal void RecordPropertyReference(OperationAnalysisContext context)
    {
        var reference = (IPropertyReferenceOperation)context.Operation;
        if (IsEffectType(reference.Type) && reference.Property.GetMethod is { } getter)
        {
            _uses.Enqueue(
                new GenericDefaultUse(MethodBodyKey(getter), reference.Syntax.GetLocation())
            );
        }
    }

    /// <summary>operation block からのメソッド本体記録</summary>
    /// <param name="context">operation block の解析文脈</param>
    internal void RecordMethodBody(OperationBlockAnalysisContext context) =>
        EffectSystem.Analyzers.Facts.MethodBodyIndex.RecordMethodBody(context, _methodBodies);

    /// <summary>generic zero-init を返す member 使用位置への診断</summary>
    /// <param name="context">compilation 終了時の解析文脈</param>
    internal void ReportDiagnostics(CompilationAnalysisContext context)
    {
        // 同一 compilation の generic flow は早期警告に限る。
        // 参照先アセンブリのジェネリック本体は解析できないため、未構築のEffectは実行時にも検証する。
        var genericDefaultMethods = new Dictionary<IMethodSymbol, bool>(
            SymbolEqualityComparer.Default
        );
        foreach (var use in _uses)
        {
            if (!genericDefaultMethods.TryGetValue(use.Method, out var returnsGenericDefault))
            {
                returnsGenericDefault =
                    _methodBodies.TryGetValue(use.Method, out var methodBody)
                    && ReturnsGenericDefault(methodBody);
                genericDefaultMethods.Add(use.Method, returnsGenericDefault);
            }

            if (returnsGenericDefault)
            {
                context.ReportDiagnostic(Diagnostic.Create(rule, use.Location));
            }
        }
    }

    /// <summary>メソッド本体が型 parameter のゼロ初期化値を返すかの判定</summary>
    /// <param name="methodBody">検査するメソッド本体</param>
    /// <returns>ゼロ初期化値へ到達する return があれば true</returns>
    private bool ReturnsGenericDefault(RecordedMethodBody methodBody)
    {
        foreach (var operationBlock in methodBody.OperationBlocks)
        {
            var walker = new GenericZeroInitializationReturnWalker(
                methodBody.Method.ReturnType,
                operationBlock.ControlFlowGraph,
                initialization
            );
            walker.Visit(operationBlock.Operation);
            if (walker.Found)
                return true;
        }

        return false;
    }

    /// <summary>既定値を返すジェネリック member の使用情報</summary>
    /// <param name="Method">使用された method または property getter</param>
    /// <param name="Location">使用位置</param>
    private sealed record GenericDefaultUse(IMethodSymbol Method, Location Location);
}
