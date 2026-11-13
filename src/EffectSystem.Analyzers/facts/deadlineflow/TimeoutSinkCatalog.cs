using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>.NET framework が提供する timeout の生成面と、その遅延を受ける引数の照合</summary>
internal static class TimeoutSinkCatalog
{
    /// <summary>遅延を受けて timeout を作る framework の member</summary>
    private static readonly ImmutableHashSet<string> SinkMembers = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "System.Threading.CancellationTokenSource..ctor",
        "System.Threading.CancellationTokenSource.CancelAfter",
        "System.Threading.Tasks.Task.Delay",
        "System.Threading.Tasks.Task.WaitAsync",
        "System.Threading.Tasks.Task.Wait",
        "System.Threading.Tasks.Task.WaitAll",
        "System.Threading.Tasks.Task.WaitAny",
        "System.Threading.Tasks.Task`1.WaitAsync",
        "System.TimeProvider.CreateTimer",
        "System.TimeProvider.CreateCancellationTokenSource",
        "System.Threading.ITimer.Change",
        "System.Threading.Timer..ctor",
        "System.Threading.Timer.Change",
        "System.Threading.PeriodicTimer..ctor",
        "System.Threading.SemaphoreSlim.Wait",
        "System.Threading.SemaphoreSlim.WaitAsync",
        "System.Threading.WaitHandle.WaitOne",
        "System.Threading.WaitHandle.WaitAll",
        "System.Threading.WaitHandle.WaitAny",
        "System.Threading.Thread.Sleep",
        "System.Threading.Thread.Join");

    /// <summary>遅延や待機時間を受ける引数の名前</summary>
    private static readonly ImmutableHashSet<string> DurationNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "delay",
        "millisecondsDelay",
        "dueTime",
        "period",
        "timeout",
        "millisecondsTimeout");

    /// <summary>framework の timeout 生成面が遅延を受ける引数の集合</summary>
    /// <param name="method">呼び出す method か constructor</param>
    /// <returns>遅延を受ける引数の序数を表す bit 集合。timeout の生成面でなければ 0</returns>
    internal static ulong DurationParameters(IMethodSymbol method)
    {
        if (!FrameworkAssemblies.IsFramework(method.ContainingAssembly) ||
            !SinkMembers.Contains(MemberKey(method)))
        {
            return 0UL;
        }

        var mask = 0UL;
        for (var index = 0; index < method.Parameters.Length; index++)
        {
            if (IsDuration(method.Parameters[index]))
                mask |= 1UL << index;
        }

        return mask;
    }

    /// <summary>型の完全名と member 名からなる照合 key</summary>
    /// <param name="method">key を作る method か constructor</param>
    /// <returns>generic 型の定義名を使う照合 key</returns>
    private static string MemberKey(IMethodSymbol method)
    {
        var type = method.ContainingType.OriginalDefinition;
        var name = method.MethodKind == MethodKind.Constructor ? ".ctor" : method.Name;
        return type.ContainingNamespace.ToDisplayString() + "." + type.MetadataName + "." + name;
    }

    /// <summary>引数が遅延か待機時間を受けるかの判定</summary>
    /// <param name="parameter">判定する引数</param>
    /// <returns>遅延を表す名前と型を持つ 64 未満の序数の引数なら true</returns>
    private static bool IsDuration(IParameterSymbol parameter) =>
        parameter.Ordinal < 64 &&
        DurationNames.Contains(parameter.Name) &&
        (parameter.Type.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_UInt32 ||
         parameter.Type.ToDisplayString() == "System.TimeSpan");
}
