using System.Linq;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>await・foreach・using が compiler の選択で呼ぶ framework の interface の member の symbol による解決</summary>
internal static class FrameworkInterfaces
{
    /// <summary>awaiter が実装すると compiler が UnsafeOnCompleted で継続を登録する interface の照合 key</summary>
    private const string CriticalNotifyCompletion =
        "System.Runtime.CompilerServices.ICriticalNotifyCompletion";

    /// <summary>awaiter が実装する継続の登録の interface の照合 key</summary>
    private const string NotifyCompletion = "System.Runtime.CompilerServices.INotifyCompletion";

    /// <summary>非同期の解放の interface の照合 key</summary>
    private const string AsyncDisposable = "System.IAsyncDisposable";

    /// <summary>型が実装する解放の interface の解放 member</summary>
    /// <param name="type">解放される値の型</param>
    /// <param name="asynchronous">非同期の解放の真偽</param>
    /// <returns>型が <c>IDisposable</c> か <c>IAsyncDisposable</c> を実装しなければ <c>null</c> となる interface の <c>Dispose</c> か <c>DisposeAsync</c></returns>
    internal static IMethodSymbol? Disposal(ITypeSymbol type, bool asynchronous)
    {
        var disposable = type.AllInterfaces.FirstOrDefault(candidate =>
            asynchronous
                ? IsFrameworkInterface(candidate, AsyncDisposable)
                : candidate.SpecialType == SpecialType.System_IDisposable
        );
        if (disposable is null)
            return null;

        return MethodOf(disposable, asynchronous ? "DisposeAsync" : "Dispose");
    }

    /// <summary>awaiter が未完了のとき compiler が呼ぶ継続の登録の interface member</summary>
    /// <param name="awaiter">GetAwaiter が返す awaiter の型</param>
    /// <returns>ICriticalNotifyCompletion を優先し未実装なら <c>null</c> となる継続登録の member</returns>
    internal static IMethodSymbol? Continuation(ITypeSymbol awaiter)
    {
        var critical = awaiter.AllInterfaces.FirstOrDefault(candidate =>
            IsFrameworkInterface(candidate, CriticalNotifyCompletion)
        );
        if (critical is not null)
            return MethodOf(critical, "UnsafeOnCompleted");

        var notify = awaiter.AllInterfaces.FirstOrDefault(candidate =>
            IsFrameworkInterface(candidate, NotifyCompletion)
        );
        return notify is null ? null : MethodOf(notify, "OnCompleted");
    }

    /// <summary>署名付き framework の assembly が宣言する指定の interface かの判定</summary>
    /// <param name="candidate">判定する interface</param>
    /// <param name="key">完全名の照合 key</param>
    /// <returns>framework の署名鍵の assembly が宣言する同じ完全名の interface なら true</returns>
    private static bool IsFrameworkInterface(INamedTypeSymbol candidate, string key) =>
        FrameworkAssemblies.IsFramework(candidate.ContainingAssembly)
        && FrameworkMemberKey.TypeKey(candidate) == key;

    /// <summary>interface が宣言する名前の method</summary>
    /// <param name="declaringInterface">member を宣言する interface</param>
    /// <param name="name">method の名前</param>
    /// <returns>interface が宣言する通常の method</returns>
    private static IMethodSymbol? MethodOf(INamedTypeSymbol declaringInterface, string name) =>
        declaringInterface
            .GetMembers(name)
            .OfType<IMethodSymbol>()
            .FirstOrDefault(method => method.MethodKind == MethodKind.Ordinary);
}
