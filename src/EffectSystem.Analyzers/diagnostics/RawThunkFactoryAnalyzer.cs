using System.Collections.Immutable;
using EffectSystem.Analyzers.Facts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics;

/// <summary>純粋核での raw thunk 著述検査</summary>
/// <remarks>EffectContext の生成関数と Effect constructor による raw thunk 著述の報告</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RawThunkFactoryAnalyzer : DiagnosticAnalyzer
{
    /// <summary>raw thunk の著述を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "EFFSYS011",
        title: "純粋核が raw thunk を著述している",
        messageFormat: "EffectContext.{0} を domain と application で呼ばない。adapter が Effect を著述し、純粋核では Bind と Map で合成する。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>raw thunk 診断の記述子集合</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Rule);

    /// <summary>raw thunk 解析の登録</summary>
    /// <param name="context">解析 action の登録先</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(startContext =>
        {
            var excludeRawThunkFactories = AnalyzerScope.IsTestProject(startContext.Compilation);
            startContext.RegisterOperationAction(
                operationContext => AnalyzeInvocation(operationContext, excludeRawThunkFactories),
                OperationKind.Invocation);
            startContext.RegisterOperationAction(
                operationContext => AnalyzeMethodReference(operationContext, excludeRawThunkFactories),
                OperationKind.MethodReference);
            startContext.RegisterOperationAction(
                operationContext => AnalyzeObjectCreation(operationContext, excludeRawThunkFactories),
                OperationKind.ObjectCreation);
        });
    }

    /// <summary>raw thunk factory 呼出しの検査</summary>
    /// <param name="context">呼出し operation の解析文脈</param>
    /// <param name="excludeRawThunkFactories">診断対象外 project なら true</param>
    private static void AnalyzeInvocation(
        OperationAnalysisContext context,
        bool excludeRawThunkFactories)
    {
        if (!AnalyzerScope.IsPureCore(AnalyzerScope.NamespaceOf(context)))
            return;

        var invocation = (IInvocationOperation)context.Operation;
        ReportRawThunkFactory(
            context,
            invocation.TargetMethod,
            invocation.Syntax.GetLocation(),
            excludeRawThunkFactories);
    }

    /// <summary>raw thunk factory の method group 参照検査</summary>
    /// <param name="context">method reference operation の解析文脈</param>
    /// <param name="excludeRawThunkFactories">診断対象外 project なら true</param>
    private static void AnalyzeMethodReference(
        OperationAnalysisContext context,
        bool excludeRawThunkFactories)
    {
        if (!AnalyzerScope.IsPureCore(AnalyzerScope.NamespaceOf(context)))
            return;

        var reference = (IMethodReferenceOperation)context.Operation;
        ReportRawThunkFactory(
            context,
            reference.Method,
            reference.Syntax.GetLocation(),
            excludeRawThunkFactories);
    }

    /// <summary>run delegate を受け取る Effect 構築の検査</summary>
    /// <param name="context">object creation operation の解析文脈</param>
    /// <param name="excludeRawThunkFactories">診断対象外 project なら true</param>
    private static void AnalyzeObjectCreation(
        OperationAnalysisContext context,
        bool excludeRawThunkFactories)
    {
        var creation = (IObjectCreationOperation)context.Operation;
        if (!AnalyzerScope.IsPureCore(AnalyzerScope.NamespaceOf(context)) ||
            excludeRawThunkFactories ||
            AnalyzerScope.IsEffectSystemDefinitionSymbol(context.ContainingSymbol) ||
            !EffectTypeFacts.IsRawThunkEffectConstructor(creation.Constructor))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            creation.Syntax.GetLocation(),
            "Effect constructor"));
    }

    /// <summary>raw thunk factory 参照位置への診断追加</summary>
    /// <param name="context">診断を追加する解析文脈</param>
    /// <param name="method">参照された factory メソッド</param>
    /// <param name="location">診断位置</param>
    /// <param name="excludeRawThunkFactories">診断対象外 project なら true</param>
    private static void ReportRawThunkFactory(
        OperationAnalysisContext context,
        IMethodSymbol method,
        Location location,
        bool excludeRawThunkFactories)
    {
        if (excludeRawThunkFactories ||
            AnalyzerScope.IsEffectSystemDefinitionSymbol(context.ContainingSymbol) ||
            !EffectTypeFacts.IsRawThunkFactory(method))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, location, method.Name));
    }
}
