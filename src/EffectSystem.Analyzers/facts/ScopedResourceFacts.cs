using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.EffectOperationFacts;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;
using static EffectSystem.Analyzers.Facts.OperationTraversalFacts;

namespace EffectSystem.Analyzers.Facts;

/// <summary>純粋核が資源の範囲を開いて使う <c>AcquireRelease</c> の形の判定</summary>
/// <remarks>
/// 取得した資源の解放を資源自身の <c>IAsyncDisposable.DisposeAsync</c> に委ね、
/// 使用では資源を <c>Provide</c> で使用の Effect の要求へ渡すだけの形は、副作用を純粋核で著述せず、
/// 資源の能力を閉包や宣言に保持しない。
/// 解放が他の処理を行う形、使用が資源を要求へ渡す以外に使う形は該当しない。
/// </remarks>
internal static class ScopedResourceFacts
{
    /// <summary>資源の解放を受ける引数の名前</summary>
    private const string ReleaseParameterName = "release";

    /// <summary>資源の使用を受ける引数の名前</summary>
    private const string UseParameterName = "use";

    /// <summary>非同期の解放の契約の metadata 名</summary>
    private const string AsyncDisposableMetadataName = "System.IAsyncDisposable";

    /// <summary>要求を設定する拡張の型の metadata 名</summary>
    private const string EffectProvisionMetadataName = "EffectSystem.Domain.EffectProvision";

    /// <summary>資源の範囲を開いて使う形の <c>AcquireRelease</c> 呼出しの識別</summary>
    /// <param name="invocation">検査する呼出し</param>
    /// <returns>解放が資源の破棄だけで、使用が資源を要求へ渡すだけなら true</returns>
    internal static bool IsScopedResourceAcquireRelease(IInvocationOperation invocation) =>
        invocation.TargetMethod.Name == "AcquireRelease"
        && IsRawThunkFactory(invocation.TargetMethod)
        && CallbackArgument(invocation, ReleaseParameterName) is { } release
        && IsDisposeOnlyRelease(release)
        && CallbackArgument(invocation, UseParameterName) is { } use
        && IsProvideOnlyUse(use);

    /// <summary>資源の範囲を開いて使う形の解放の引数の識別</summary>
    /// <param name="argument">検査する引数</param>
    /// <returns>その形の <c>AcquireRelease</c> の解放の引数なら true</returns>
    internal static bool IsScopedResourceReleaseArgument(IArgumentOperation argument) =>
        argument.Parameter?.Name == ReleaseParameterName
        && argument.Parent is IInvocationOperation invocation
        && IsScopedResourceAcquireRelease(invocation);

    /// <summary>資源の範囲を開いて使う形の解放か使用が受ける資源の引数の識別</summary>
    /// <param name="function">引数を持つ匿名関数</param>
    /// <param name="parameter">検査する引数</param>
    /// <returns>その形の解放か使用の第一引数なら true</returns>
    internal static bool IsScopedResourceParameter(
        IAnonymousFunctionOperation function,
        IParameterSymbol parameter
    ) =>
        parameter.Ordinal == 0
        && SymbolEqualityComparer.Default.Equals(parameter.ContainingSymbol, function.Symbol)
        && AssociatedInvocation(function) is { } invocation
        && IsScopedResourceAcquireRelease(invocation)
        && (
            ReferenceEquals(CallbackArgument(invocation, ReleaseParameterName), function)
            || ReferenceEquals(CallbackArgument(invocation, UseParameterName), function)
        );

    /// <summary>指定した名前の引数に渡された匿名関数の取得</summary>
    /// <param name="invocation">引数を持つ呼出し</param>
    /// <param name="parameterName">引数の名前</param>
    /// <returns>匿名関数または null</returns>
    private static IAnonymousFunctionOperation? CallbackArgument(
        IInvocationOperation invocation,
        string parameterName
    )
    {
        foreach (var argument in invocation.Arguments)
        {
            if (argument.Parameter?.Name != parameterName)
                continue;

            var value = UnwrapConversionsAndParentheses(argument.Value);
            if (value is IDelegateCreationOperation creation)
                value = UnwrapConversionsAndParentheses(creation.Target);
            return value as IAnonymousFunctionOperation;
        }

        return null;
    }

    /// <summary>資源自身の非同期の破棄だけを返す解放の識別</summary>
    /// <param name="release">解放の匿名関数</param>
    /// <returns>本体が第一引数の <c>IAsyncDisposable.DisposeAsync</c> の呼出しを返すだけなら true</returns>
    private static bool IsDisposeOnlyRelease(IAnonymousFunctionOperation release)
    {
        if (
            release.Symbol.IsAsync
            || release.Symbol.Parameters.Length == 0
            || SingleReturnedValue(release) is not IInvocationOperation disposal
            || disposal.Instance is null
            || !IsParameterReference(disposal.Instance, release.Symbol.Parameters[0])
        )
        {
            return false;
        }

        var asyncDisposable = release.SemanticModel?.Compilation.GetTypeByMetadataName(
            AsyncDisposableMetadataName
        );
        if (
            asyncDisposable?.GetMembers("DisposeAsync").FirstOrDefault()
            is not IMethodSymbol contract
        )
        {
            return false;
        }

        var method = disposal.TargetMethod.OriginalDefinition;
        if (SymbolEqualityComparer.Default.Equals(method, contract))
            return true;

        var resourceType = release.Symbol.Parameters[0].Type;
        return SymbolEqualityComparer.Default.Equals(
            resourceType.FindImplementationForInterfaceMember(contract),
            method
        );
    }

    /// <summary>資源を使用の Effect の要求へ渡すだけの使用の識別</summary>
    /// <param name="use">使用の匿名関数</param>
    /// <returns>本体が第一引数を <c>Provide</c> の要求へ一度だけ渡すだけなら true</returns>
    private static bool IsProvideOnlyUse(IAnonymousFunctionOperation use)
    {
        if (
            use.Symbol.IsAsync
            || use.Symbol.Parameters.Length != 1
            || SingleReturnedValue(use) is not IInvocationOperation provision
            || provision.TargetMethod.Name != "Provide"
            || !IsEffectType(provision.Type)
            || !(
                IsEffectType(provision.TargetMethod.ContainingType)
                || provision.TargetMethod.ContainingType.ToDisplayString()
                    == EffectProvisionMetadataName
            )
        )
        {
            return false;
        }

        var resource = use.Symbol.Parameters[0];
        var provided = provision.Arguments.FirstOrDefault(argument =>
            argument.Parameter?.Name == "requirements"
        );
        if (provided is null || !IsParameterReference(provided.Value, resource))
            return false;

        var references = use
            .Body.Descendants()
            .OfType<IParameterReferenceOperation>()
            .Count(reference =>
                SymbolEqualityComparer.Default.Equals(reference.Parameter, resource)
            );
        return references == 1;
    }

    /// <summary>本体が一つの値を返すだけの匿名関数の返す値</summary>
    /// <param name="function">検査する匿名関数</param>
    /// <returns>変換を除いた返す値または null</returns>
    private static IOperation? SingleReturnedValue(IAnonymousFunctionOperation function) =>
        function.Body.Operations.Length == 1
        && function.Body.Operations[0] is IReturnOperation { ReturnedValue: { } returned }
            ? UnwrapConversionsAndParentheses(returned)
            : null;

    /// <summary>指定した引数への参照の識別</summary>
    /// <param name="operation">検査する operation</param>
    /// <param name="parameter">照合する引数</param>
    /// <returns>変換を除いて引数の参照なら true</returns>
    private static bool IsParameterReference(IOperation operation, IParameterSymbol parameter) =>
        UnwrapConversionsAndParentheses(operation) is IParameterReferenceOperation reference
        && SymbolEqualityComparer.Default.Equals(reference.Parameter, parameter);
}
