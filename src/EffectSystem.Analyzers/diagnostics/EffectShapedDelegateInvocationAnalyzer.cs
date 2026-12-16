using System.Collections.Immutable;
using EffectSystem.Analyzers.Facts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics;

/// <summary>副作用を実行できるデリゲートの使用の、Domain および Application のコードでの検査</summary>
/// <remarks>
/// 戻り値が <c>void</c>、<c>Task</c>、<c>ValueTask</c> などのデリゲートを呼び出した場合、またはメソッドやコンストラクターへ渡した場合の EFFSYS013 の報告。
/// 資源の <c>DisposeAsync</c> だけを返す <c>AcquireRelease</c> の解放は、資源の範囲を開く形として報告しない。
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EffectShapedDelegateInvocationAnalyzer : DiagnosticAnalyzer
{
    /// <summary>副作用を実行できるデリゲートの使用を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "EFFSYS013",
        title: "純粋核が effect-shaped delegate を実行している",
        messageFormat: "effect-shaped delegate {0} を domain と application で実行しない。副作用を Effect として記述する。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>このアナライザーが報告する EFFSYS013 の診断情報の取得</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Rule);

    /// <summary>メソッド呼び出しとオブジェクト作成に対する解析処理の登録</summary>
    /// <param name="context">解析処理を登録するコンテキスト</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(startContext =>
        {
            var excludePureCoreEffectInvocations = AnalyzerScope.IsTestProject(
                startContext.Compilation
            );
            startContext.RegisterOperationAction(
                operationContext =>
                    AnalyzeInvocation(operationContext, excludePureCoreEffectInvocations),
                OperationKind.Invocation
            );
            startContext.RegisterOperationAction(
                operationContext =>
                    AnalyzeObjectCreation(operationContext, excludePureCoreEffectInvocations),
                OperationKind.ObjectCreation
            );
        });
    }

    /// <summary>デリゲートの呼び出しと引数への受け渡しの検査</summary>
    /// <param name="context">呼出し operation の解析文脈</param>
    /// <param name="excludePureCoreEffectInvocations">診断対象外 project なら true</param>
    private static void AnalyzeInvocation(
        OperationAnalysisContext context,
        bool excludePureCoreEffectInvocations
    )
    {
        var invocation = (IInvocationOperation)context.Operation;
        ReportArguments(context, invocation.Arguments, excludePureCoreEffectInvocations);

        if (!AnalyzerScope.IsPureCore(AnalyzerScope.NamespaceOf(context)))
            return;

        ReportDelegateInvocation(
            context,
            invocation.TargetMethod,
            invocation.Syntax.GetLocation(),
            excludePureCoreEffectInvocations
        );
    }

    /// <summary>constructor 引数にある delegate 転送の検査</summary>
    /// <param name="context">object creation operation の解析文脈</param>
    /// <param name="excludePureCoreEffectInvocations">診断対象外 project なら true</param>
    private static void AnalyzeObjectCreation(
        OperationAnalysisContext context,
        bool excludePureCoreEffectInvocations
    )
    {
        var creation = (IObjectCreationOperation)context.Operation;
        ReportArguments(context, creation.Arguments, excludePureCoreEffectInvocations);
    }

    /// <summary>副作用を実行できるデリゲートの直接呼び出しの報告</summary>
    /// <param name="context">診断を追加する解析文脈</param>
    /// <param name="method">呼出し対象の delegate メソッド</param>
    /// <param name="location">診断位置</param>
    /// <param name="excludePureCoreEffectInvocations">診断対象外 project なら true</param>
    private static void ReportDelegateInvocation(
        OperationAnalysisContext context,
        IMethodSymbol method,
        Location location,
        bool excludePureCoreEffectInvocations
    )
    {
        if (
            excludePureCoreEffectInvocations
            || AnalyzerScope.IsEffectSystemDefinitionSymbol(context.ContainingSymbol)
            || method.MethodKind != MethodKind.DelegateInvoke
            || !EffectDelegateFacts.IsEffectShapedDelegate(
                method.ContainingType,
                includeGenericTaskReturns: true
            )
        )
        {
            return;
        }

        context.ReportDiagnostic(
            Diagnostic.Create(
                Rule,
                location,
                method.ContainingType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
            )
        );
    }

    /// <summary>副作用を実行できるデリゲートを別のメソッドへ渡した位置の報告</summary>
    /// <param name="context">診断を追加する解析文脈</param>
    /// <param name="arguments">転送先へ渡された引数列</param>
    /// <param name="excludePureCoreEffectInvocations">診断対象外 project なら true</param>
    private static void ReportArguments(
        OperationAnalysisContext context,
        ImmutableArray<IArgumentOperation> arguments,
        bool excludePureCoreEffectInvocations
    )
    {
        if (
            excludePureCoreEffectInvocations
            || !AnalyzerScope.IsPureCore(AnalyzerScope.NamespaceOf(context))
            || AnalyzerScope.IsEffectSystemDefinitionSymbol(context.ContainingSymbol)
        )
        {
            return;
        }

        foreach (
            var argumentValue in arguments
                .Where(argument => !ScopedResourceFacts.IsScopedResourceReleaseArgument(argument))
                .Select(argument => argument.Value)
                .Where(value =>
                    value.Type is { } type
                    && EffectDelegateFacts.IsEffectShapedDelegate(
                        type,
                        includeGenericTaskReturns: true
                    )
                )
        )
        {
            var type = argumentValue.Type!;

            context.ReportDiagnostic(
                Diagnostic.Create(
                    Rule,
                    argumentValue.Syntax.GetLocation(),
                    type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
                )
            );
        }
    }
}
