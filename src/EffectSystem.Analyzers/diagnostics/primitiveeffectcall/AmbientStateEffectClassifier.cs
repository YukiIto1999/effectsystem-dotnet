using System;
using System.Collections.Immutable;

namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>環境変数や現在の作業ディレクトリなど、プロセスの共有状態へアクセスする操作の判定</summary>
internal static class AmbientStateEffectClassifier
{
    /// <summary>Environment の周辺状態操作を識別するメソッド名集合</summary>
    private static readonly ImmutableHashSet<string> EnvironmentMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Exit",
        "ExpandEnvironment\u0056ariables",
        "FailFast",
        "GetCommandLineArgs",
        "GetEnvironment\u0056ariable",
        "GetEnvironment\u0056ariables",
        "GetFolderPath",
        "GetLogicalDrives",
        "SetEnvironment\u0056ariable"
    );

    /// <summary>Process の外部状態操作を識別するメソッド名集合</summary>
    private static readonly ImmutableHashSet<string> ProcessMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Close",
        "CloseMainWindow",
        "EnterDebugMode",
        "GetCurrentProcess",
        "GetProcessById",
        "GetProcesses",
        "GetProcessesByName",
        "Kill",
        "LeaveDebugMode",
        "Refresh",
        "Start",
        "WaitForExit",
        "WaitForExitAsync",
        "WaitForInputIdle"
    );

    /// <summary>Environment から周辺状態を読むプロパティ名集合</summary>
    /// <remarks>setter を持つ static property(CurrentDirectory、ExitCode)は可変の global 状態として別に判定する</remarks>
    private static readonly ImmutableHashSet<string> EnvironmentProperties =
        ImmutableHashSet.Create(
            StringComparer.Ordinal,
            "CommandLine",
            "CurrentManagedThreadId",
            "HasShutdownStarted",
            "Is64BitOperatingSystem",
            "Is64BitProcess",
            "MachineName",
            "OSVersion",
            "ProcessId",
            "ProcessorCount",
            "ProcessPath",
            "StackTrace",
            "SystemDirectory",
            "SystemPageSize",
            "TickCount",
            "TickCount64",
            "UserDomainName",
            "UserInteractive",
            "UserName",
            "Version",
            "WorkingSet"
        );

    /// <summary>Process から実行状態を読むプロパティ名集合</summary>
    private static readonly ImmutableHashSet<string> ProcessProperties = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "BasePriority",
        "EnableRaisingEvents",
        "ExitCode",
        "ExitTime",
        "Handle",
        "HandleCount",
        "HasExited",
        "Id",
        "MainModule",
        "MainWindowHandle",
        "MainWindowTitle",
        "Modules",
        "NonpagedSystemMemorySize64",
        "PagedMemorySize64",
        "PagedSystemMemorySize64",
        "PeakPagedMemorySize64",
        "PeakVirtualMemorySize64",
        "PeakWorkingSet64",
        "PriorityBoostEnabled",
        "PriorityClass",
        "PrivateMemorySize64",
        "ProcessorAffinity",
        "Responding",
        "SessionId",
        "StartInfo",
        "StartTime",
        "Threads",
        "TotalProcessorTime",
        "UserProcessorTime",
        "VirtualMemorySize64",
        "WorkingSet64"
    );

    /// <summary>メソッドが周辺状態へ依存するかの判定</summary>
    /// <param name="type">宣言型の完全名</param>
    /// <param name="name">メソッド名</param>
    /// <returns>周辺状態へ依存するなら true</returns>
    internal static bool IsMethod(string type, string name) =>
        (
            type == "System.Diagnostics.Stopwatch"
            && (
                name == "GetElapsedTime"
                || name == "GetTimestamp"
                || name == "Restart"
                || name == "Start"
                || name == "StartNew"
                || name == "Stop"
            )
        )
        || (type == "System.Environment" && EnvironmentMethods.Contains(name))
        || (type == "System.Diagnostics.Process" && ProcessMethods.Contains(name));

    /// <summary>プロパティが周辺状態を公開するかの判定</summary>
    /// <param name="type">宣言型の完全名</param>
    /// <param name="name">プロパティ名</param>
    /// <returns>周辺状態を公開するなら true</returns>
    internal static bool IsProperty(string type, string name) =>
        (type == "System.Environment" && EnvironmentProperties.Contains(name))
        || (type == "System.Diagnostics.Process" && ProcessProperties.Contains(name))
        || (
            type == "System.Diagnostics.Stopwatch"
            && (name == "Elapsed" || name == "ElapsedMilliseconds" || name == "ElapsedTicks")
        );
}
