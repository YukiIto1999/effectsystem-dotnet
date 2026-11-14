using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>登録済みの callback を起動せず EffectRuntime.Run へ届かないと扱う framework の member の明示的な一覧</summary>
internal static class RunFreeFrameworkCatalog
{
    /// <summary>値の演算と状態を持たない定数だけを持つ全ての member を Run へ届かないと扱う framework の型</summary>
    private static readonly ImmutableHashSet<string> UniformTypes = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "System.TimeSpan",
        "System.DateTimeOffset",
        "System.DateTime",
        "System.Math",
        "System.Threading.Timeout",
        "System.Threading.CancellationToken"
    );

    /// <summary>callback を起動する Cancel・SetResult・Lazy.Value を載せない Run へ届かないと扱う framework の個別の member</summary>
    private static readonly ImmutableHashSet<string> Members = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "System.Threading.Tasks.Task::Delay",
        "System.Threading.Tasks.Task::get_CompletedTask",
        "System.Threading.Tasks.Task::ConfigureAwait",
        "System.Threading.CancellationTokenSource::.ctor",
        "System.Threading.CancellationTokenSource::CancelAfter",
        "System.Threading.CancellationTokenSource::Dispose",
        "System.Threading.CancellationTokenSource::get_Token",
        "System.Threading.CancellationTokenSource::CreateLinkedTokenSource",
        "System.Object::.ctor",
        "System.Console::Write",
        "System.Console::WriteLine"
    );

    /// <summary>await しても利用側のコードを起動しないと扱う framework の Task を基にした awaitable 型</summary>
    private static readonly ImmutableHashSet<string> Awaitables = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "System.Threading.Tasks.Task",
        "System.Threading.Tasks.Task`1",
        "System.Runtime.CompilerServices.ConfiguredTaskAwaitable",
        "System.Runtime.CompilerServices.ConfiguredTaskAwaitable`1"
    );

    /// <summary>利用側の IValueTaskSource を包み得るので値の起源を証明できる場合だけ await を Run へ届かないと扱う framework の awaitable 型</summary>
    private static readonly ImmutableHashSet<string> SourceBackedAwaitables =
        ImmutableHashSet.Create(
            StringComparer.Ordinal,
            "System.Threading.Tasks.ValueTask",
            "System.Threading.Tasks.ValueTask`1",
            "System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable",
            "System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable`1"
        );

    /// <summary>戻り値の実行時型が framework 内で固定される資源の factory</summary>
    private static readonly ImmutableHashSet<string> ResourceFactories = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "System.Threading.CancellationTokenSource::CreateLinkedTokenSource"
    );

    /// <summary>framework の呼出しが EffectRuntime.Run へ届かないと扱えるかの判定</summary>
    /// <param name="method">呼び出す method か constructor</param>
    /// <returns>署名付き framework の一覧にあり実行時の型で決まる呼出し先と callback になり得る引数を持たない member なら true</returns>
    internal static bool IsRunFree(IMethodSymbol method) =>
        FrameworkAssemblies.IsFramework(method.ContainingAssembly)
        && !method.IsGenericMethod
        && IsExactDispatch(method)
        && method.Parameters.All(parameter => CannotCarryCallback(parameter.Type))
        && (
            UniformTypes.Contains(FrameworkMemberKey.TypeKey(method.ContainingType))
            || Members.Contains(FrameworkMemberKey.Of(method))
        );

    /// <summary>型の値によらず await しても利用側のコードを起動しない framework の awaitable かの判定</summary>
    /// <param name="type">await する式の型</param>
    /// <returns>署名付き framework の Task を基にした型なら true</returns>
    internal static bool IsRunFreeAwaitable(ITypeSymbol? type) =>
        type is INamedTypeSymbol named
        && FrameworkAssemblies.IsFramework(type.ContainingAssembly)
        && Awaitables.Contains(FrameworkMemberKey.TypeKey(named));

    /// <summary>値の起源によって await が利用側の IValueTaskSource を起動し得る framework の awaitable かの判定</summary>
    /// <param name="type">await する式の型</param>
    /// <returns>署名付き framework の ValueTask 系の型なら true</returns>
    internal static bool IsSourceBackedAwaitable(ITypeSymbol? type) =>
        type is INamedTypeSymbol named
        && FrameworkAssemblies.IsFramework(type.ContainingAssembly)
        && SourceBackedAwaitables.Contains(FrameworkMemberKey.TypeKey(named));

    /// <summary>framework が自分で作る型の resource を返す factory の判定</summary>
    /// <param name="method">呼び出す method</param>
    /// <returns>利用側の callback や派生型を受け取らない署名付き framework の既知の factory なら true</returns>
    internal static bool IsFrameworkResourceFactory(IMethodSymbol method) =>
        FrameworkAssemblies.IsFramework(method.ContainingAssembly)
        && method.IsStatic
        && !method.IsGenericMethod
        && method.Parameters.All(parameter => CannotCarryCallback(parameter.Type))
        && ResourceFactories.Contains(FrameworkMemberKey.Of(method));

    /// <summary>呼出し先が受信側の実行時の型で変わらないかの判定</summary>
    /// <param name="method">判定する method</param>
    /// <returns>静的な member・sealed な型か値型の member・virtual でない member のいずれかなら true</returns>
    private static bool IsExactDispatch(IMethodSymbol method) =>
        method.IsStatic
        || method.ContainingType.IsSealed
        || method.ContainingType.IsValueType
        || !(method.IsVirtual || method.IsAbstract || method.IsOverride);

    /// <summary>型の値が利用側の callback や override を運べないかの判定</summary>
    /// <param name="type">判定する引数の型</param>
    /// <returns>delegate・型引数・dynamic・派生可能な型・interface を除く値型か sealed な型なら true</returns>
    private static bool CannotCarryCallback(ITypeSymbol type) =>
        type switch
        {
            IArrayTypeSymbol array => CannotCarryCallback(array.ElementType),
            ITypeParameterSymbol => false,
            IDynamicTypeSymbol => false,
            _ => type.TypeKind != TypeKind.Delegate && (type.IsValueType || type.IsSealed),
        };
}
