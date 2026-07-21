using System.Collections.Immutable;
using EffectSystem.Analyzers.Facts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics;

/// <summary>純粋核での effect-shaped delegate 実行検査</summary>
/// <remarks>delegate invocation と higher-order callee への引数転送を単一 operation の静的型から報告する。</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EffectShapedDelegateInvocationAnalyzer : DiagnosticAnalyzer
{
    /// <summary>effect-shaped delegate の実行を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "EFFSYS013",
        title: "純粋核が effect-shaped delegate を実行している",
        messageFormat: "effect-shaped delegate {0} を domain と application で実行しない。副作用を Effect として記述する。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>effect-shaped delegate 診断の記述子集合</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Rule);

    /// <summary>effect-shaped delegate 解析の登録</summary>
    /// <param name="context">解析 action の登録先</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(startContext =>
        {
            var excludePureCoreEffectInvocations = AnalyzerScope.IsTestProject(startContext.Compilation);
            startContext.RegisterOperationAction(
                operationContext => AnalyzeInvocation(operationContext, excludePureCoreEffectInvocations),
                OperationKind.Invocation);
            startContext.RegisterOperationAction(
                operationContext => AnalyzeObjectCreation(operationContext, excludePureCoreEffectInvocations),
                OperationKind.ObjectCreation);
        });
    }

    /// <summary>effect-shaped delegate operation の検査</summary>
    /// <param name="context">呼出し operation の解析文脈</param>
    /// <param name="excludePureCoreEffectInvocations">診断対象外 project なら true</param>
    private static void AnalyzeInvocation(
        OperationAnalysisContext context,
        bool excludePureCoreEffectInvocations)
    {
        var invocation = (IInvocationOperation)context.Operation;
        ReportArguments(context, invocation.Arguments, excludePureCoreEffectInvocations);

        if (!AnalyzerScope.IsPureCore(AnalyzerScope.NamespaceOf(context)))
            return;

        ReportDelegateInvocation(
            context,
            invocation.TargetMethod,
            invocation.Syntax.GetLocation(),
            excludePureCoreEffectInvocations);
    }

    /// <summary>constructor 引数にある delegate 転送の検査</summary>
    /// <param name="context">object creation operation の解析文脈</param>
    /// <param name="excludePureCoreEffectInvocations">診断対象外 project なら true</param>
    private static void AnalyzeObjectCreation(
        OperationAnalysisContext context,
        bool excludePureCoreEffectInvocations)
    {
        var creation = (IObjectCreationOperation)context.Operation;
        ReportArguments(context, creation.Arguments, excludePureCoreEffectInvocations);
    }

    /// <summary>effect-shaped delegate 直接実行の報告</summary>
    /// <param name="context">診断を追加する解析文脈</param>
    /// <param name="method">呼出し対象の delegate メソッド</param>
    /// <param name="location">診断位置</param>
    /// <param name="excludePureCoreEffectInvocations">診断対象外 project なら true</param>
    private static void ReportDelegateInvocation(
        OperationAnalysisContext context,
        IMethodSymbol method,
        Location location,
        bool excludePureCoreEffectInvocations)
    {
        if (excludePureCoreEffectInvocations ||
            AnalyzerScope.IsEffectSystemDefinitionSymbol(context.ContainingSymbol) ||
            method.MethodKind != MethodKind.DelegateInvoke ||
            !EffectDelegateFacts.IsEffectShapedDelegate(method.ContainingType, includeGenericTaskReturns: true))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            location,
            method.ContainingType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
    }

    /// <summary>高階呼出しへ転送された effect-shaped delegate の報告</summary>
    /// <param name="context">診断を追加する解析文脈</param>
    /// <param name="arguments">転送先へ渡された引数列</param>
    /// <param name="excludePureCoreEffectInvocations">診断対象外 project なら true</param>
    private static void ReportArguments(
        OperationAnalysisContext context,
        ImmutableArray<IArgumentOperation> arguments,
        bool excludePureCoreEffectInvocations)
    {
        if (excludePureCoreEffectInvocations ||
            !AnalyzerScope.IsPureCore(AnalyzerScope.NamespaceOf(context)) ||
            AnalyzerScope.IsEffectSystemDefinitionSymbol(context.ContainingSymbol))
        {
            return;
        }

        foreach (var argumentValue in arguments
            .Select(argument => argument.Value)
            .Where(value =>
                value.Type is { } type &&
                EffectDelegateFacts.IsEffectShapedDelegate(
                    type,
                    includeGenericTaskReturns: true)))
        {
            var type = argumentValue.Type!;

            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                argumentValue.Syntax.GetLocation(),
                type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
        }
    }
}
