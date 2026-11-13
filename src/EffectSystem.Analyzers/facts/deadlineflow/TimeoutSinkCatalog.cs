using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>.NET framework の timeout 生成面が遅延を受け取る引数の照合</summary>
internal static class TimeoutSinkCatalog
{
    /// <summary>遅延を受けて timeout を作る framework の member</summary>
    private static readonly ImmutableHashSet<string> SinkMembers = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "System.Threading.CancellationTokenSource::.ctor",
        "System.Threading.CancellationTokenSource::CancelAfter",
        "System.Threading.Tasks.Task::Delay",
        "System.Threading.Tasks.Task::WaitAsync",
        "System.Threading.Tasks.Task::Wait",
        "System.Threading.Tasks.Task::WaitAll",
        "System.Threading.Tasks.Task::WaitAny",
        "System.Threading.Tasks.Task`1::WaitAsync",
        "System.TimeProvider::CreateTimer",
        "System.TimeProvider::CreateCancellationTokenSource",
        "System.Threading.ITimer::Change",
        "System.Threading.Timer::.ctor",
        "System.Threading.Timer::Change",
        "System.Threading.PeriodicTimer::.ctor",
        "System.Threading.SemaphoreSlim::Wait",
        "System.Threading.SemaphoreSlim::WaitAsync",
        "System.Threading.WaitHandle::WaitOne",
        "System.Threading.WaitHandle::WaitAll",
        "System.Threading.WaitHandle::WaitAny",
        "System.Threading.Thread::Sleep",
        "System.Threading.Thread::Join"
    );

    /// <summary>遅延や待機時間を受ける引数の名前</summary>
    private static readonly ImmutableHashSet<string> DurationNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "delay",
        "millisecondsDelay",
        "dueTime",
        "period",
        "timeout",
        "millisecondsTimeout"
    );

    /// <summary>framework の timeout 生成面が遅延を受ける引数の集合</summary>
    /// <param name="method">呼び出す method か constructor</param>
    /// <returns>timeout の生成面でなければ空となる遅延を受ける引数の集合</returns>
    internal static ParameterSet DurationParameters(IMethodSymbol method)
    {
        if (
            !FrameworkAssemblies.IsFramework(method.ContainingAssembly)
            || !SinkMembers.Contains(FrameworkMemberKey.Of(method))
        )
        {
            return ParameterSet.Empty;
        }

        return method
            .Parameters.Where(IsDuration)
            .Aggregate(ParameterSet.Empty, (set, parameter) => set.Add(parameter));
    }

    /// <summary>引数が遅延か待機時間を受けるかの判定</summary>
    /// <param name="parameter">判定する引数</param>
    /// <returns>遅延を表す名前と型を持つ引数なら true</returns>
    private static bool IsDuration(IParameterSymbol parameter) =>
        DurationNames.Contains(parameter.Name)
        && (
            parameter.Type.SpecialType
                is SpecialType.System_Int32
                    or SpecialType.System_Int64
                    or SpecialType.System_UInt32
            || parameter.Type.ToDisplayString() == "System.TimeSpan"
        );
}
