using System.Collections.Immutable;
using EffectSystem.Analyzers.Facts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics;

/// <summary>低水準な <c>Effect</c> 作成 API の使用の、Domain および Application のコードでの検査</summary>
/// <remarks>
/// <c>EffectContext.Sync</c>、<c>Try</c>、<c>AcquireRelease</c>、実行関数を受け取るコンストラクターの呼び出しやメソッド参照への EFFSYS011 の報告。
/// 解放が資源の <c>DisposeAsync</c> だけで、使用が資源を <c>Provide</c> へ渡すだけの <c>AcquireRelease</c> は、
/// 純粋核が副作用を著述せずに資源の範囲を開く形として報告しない。
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RawThunkFactoryAnalyzer : DiagnosticAnalyzer
{
    /// <summary>低水準な <c>Effect</c> 作成 API の使用を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "EFFSYS011",
        title: "純粋核が raw thunk を著述している",
        messageFormat: "EffectContext.{0} を domain と application で呼ばない。adapter が Effect を著述し、純粋核では Bind と Map で合成する。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>このアナライザーが報告する EFFSYS011 の診断情報の取得</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Rule);

    /// <summary>メソッド呼び出し、メソッド参照、オブジェクト作成に対する解析処理の登録</summary>
    /// <param name="context">解析処理を登録するコンテキスト</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(startContext =>
        {
            var excludeRawThunkFactories = AnalyzerScope.IsTestProject(startContext.Compilation);
            startContext.RegisterOperationAction(
                operationContext => AnalyzeInvocation(operationContext, excludeRawThunkFactories),
                OperationKind.Invocation
            );
            startContext.RegisterOperationAction(
                operationContext =>
                    AnalyzeMethodReference(operationContext, excludeRawThunkFactories),
                OperationKind.MethodReference
            );
            startContext.RegisterOperationAction(
                operationContext =>
                    AnalyzeObjectCreation(operationContext, excludeRawThunkFactories),
                OperationKind.ObjectCreation
            );
        });
    }

    /// <summary>低水準な <c>Effect</c> 作成メソッドの呼び出しの検査</summary>
    /// <param name="context">呼出し operation の解析文脈</param>
    /// <param name="excludeRawThunkFactories">診断対象外 project なら true</param>
    private static void AnalyzeInvocation(
        OperationAnalysisContext context,
        bool excludeRawThunkFactories
    )
    {
        if (!AnalyzerScope.IsPureCore(AnalyzerScope.NamespaceOf(context)))
            return;

        var invocation = (IInvocationOperation)context.Operation;
        if (ScopedResourceFacts.IsScopedResourceAcquireRelease(invocation))
            return;

        ReportRawThunkFactory(
            context,
            invocation.TargetMethod,
            invocation.Syntax.GetLocation(),
            excludeRawThunkFactories
        );
    }

    /// <summary>低水準な <c>Effect</c> 作成メソッドの参照の検査</summary>
    /// <param name="context">method reference operation の解析文脈</param>
    /// <param name="excludeRawThunkFactories">診断対象外 project なら true</param>
    private static void AnalyzeMethodReference(
        OperationAnalysisContext context,
        bool excludeRawThunkFactories
    )
    {
        if (!AnalyzerScope.IsPureCore(AnalyzerScope.NamespaceOf(context)))
            return;

        var reference = (IMethodReferenceOperation)context.Operation;
        ReportRawThunkFactory(
            context,
            reference.Method,
            reference.Syntax.GetLocation(),
            excludeRawThunkFactories
        );
    }

    /// <summary>run delegate を受け取る Effect 構築の検査</summary>
    /// <param name="context">object creation operation の解析文脈</param>
    /// <param name="excludeRawThunkFactories">診断対象外 project なら true</param>
    private static void AnalyzeObjectCreation(
        OperationAnalysisContext context,
        bool excludeRawThunkFactories
    )
    {
        var creation = (IObjectCreationOperation)context.Operation;
        if (
            !AnalyzerScope.IsPureCore(AnalyzerScope.NamespaceOf(context))
            || excludeRawThunkFactories
            || AnalyzerScope.IsEffectSystemDefinitionSymbol(context.ContainingSymbol)
            || !EffectTypeFacts.IsRawThunkEffectConstructor(creation.Constructor)
        )
        {
            return;
        }

        context.ReportDiagnostic(
            Diagnostic.Create(Rule, creation.Syntax.GetLocation(), "Effect constructor")
        );
    }

    /// <summary>低水準な <c>Effect</c> 作成メソッドの参照位置への診断の追加</summary>
    /// <param name="context">診断を追加する解析文脈</param>
    /// <param name="method">参照された factory メソッド</param>
    /// <param name="location">診断位置</param>
    /// <param name="excludeRawThunkFactories">診断対象外 project なら true</param>
    private static void ReportRawThunkFactory(
        OperationAnalysisContext context,
        IMethodSymbol method,
        Location location,
        bool excludeRawThunkFactories
    )
    {
        if (
            excludeRawThunkFactories
            || AnalyzerScope.IsEffectSystemDefinitionSymbol(context.ContainingSymbol)
            || !EffectTypeFacts.IsRawThunkFactory(method)
        )
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, location, method.Name));
    }
}
