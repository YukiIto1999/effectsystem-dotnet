using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>周辺状態として掲げた Environment、Process、Stopwatch の member 一覧の原始効果診断</summary>
public sealed class Effsys001AmbientCatalogTests
{
    /// <summary>掲げた Environment、Process、Stopwatch の全 method への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_environment_process_and_stopwatch_method()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class AmbientMethods
            {
                internal static void Environment()
                {
                    System.Environment.Exit(0);
                    _ = System.Environment.ExpandEnvironmentVariables("%HOME%");
                    System.Environment.FailFast("stop");
                    _ = System.Environment.GetCommandLineArgs();
                    _ = System.Environment.GetEnvironmentVariable("HOME");
                    _ = System.Environment.GetEnvironmentVariables();
                    _ = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
                    _ = System.Environment.GetLogicalDrives();
                    System.Environment.SetEnvironmentVariable("HOME", "/");
                }

                internal static void Process(System.Diagnostics.Process process)
                {
                    process.Close();
                    _ = process.CloseMainWindow();
                    System.Diagnostics.Process.EnterDebugMode();
                    _ = System.Diagnostics.Process.GetCurrentProcess();
                    _ = System.Diagnostics.Process.GetProcessById(1);
                    _ = System.Diagnostics.Process.GetProcesses();
                    _ = System.Diagnostics.Process.GetProcessesByName("worker");
                    process.Kill();
                    System.Diagnostics.Process.LeaveDebugMode();
                    process.Refresh();
                    _ = process.Start();
                    process.WaitForExit();
                    _ = process.WaitForExitAsync();
                    _ = process.WaitForInputIdle();
                }

                internal static void Stopwatch(System.Diagnostics.Stopwatch stopwatch)
                {
                    _ = System.Diagnostics.Stopwatch.GetElapsedTime(0L);
                    _ = System.Diagnostics.Stopwatch.GetTimestamp();
                    stopwatch.Restart();
                    stopwatch.Start();
                    _ = System.Diagnostics.Stopwatch.StartNew();
                    stopwatch.Stop();
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 9 + 14 + 6).ToArray());
    }

    /// <summary>掲げた Environment、Stopwatch の全 property への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_environment_and_stopwatch_property()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class AmbientProperties
            {
                internal static void Environment()
                {
                    _ = System.Environment.CommandLine;
                    _ = System.Environment.CurrentDirectory;
                    _ = System.Environment.CurrentManagedThreadId;
                    _ = System.Environment.ExitCode;
                    _ = System.Environment.HasShutdownStarted;
                    _ = System.Environment.Is64BitOperatingSystem;
                    _ = System.Environment.Is64BitProcess;
                    _ = System.Environment.MachineName;
                    _ = System.Environment.OSVersion;
                    _ = System.Environment.ProcessId;
                    _ = System.Environment.ProcessorCount;
                    _ = System.Environment.ProcessPath;
                    _ = System.Environment.StackTrace;
                    _ = System.Environment.SystemDirectory;
                    _ = System.Environment.SystemPageSize;
                    _ = System.Environment.TickCount;
                    _ = System.Environment.TickCount64;
                    _ = System.Environment.UserDomainName;
                    _ = System.Environment.UserInteractive;
                    _ = System.Environment.UserName;
                    _ = System.Environment.Version;
                    _ = System.Environment.WorkingSet;
                }

                internal static void Stopwatch(System.Diagnostics.Stopwatch stopwatch)
                {
                    _ = stopwatch.Elapsed;
                    _ = stopwatch.ElapsedMilliseconds;
                    _ = stopwatch.ElapsedTicks;
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 22 + 3).ToArray());
    }

    /// <summary>掲げた Process の全 property への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_process_property()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class ProcessProperties
            {
                internal static void Read(System.Diagnostics.Process process)
                {
                    _ = process.BasePriority;
                    _ = process.EnableRaisingEvents;
                    _ = process.ExitCode;
                    _ = process.ExitTime;
                    _ = process.Handle;
                    _ = process.HandleCount;
                    _ = process.HasExited;
                    _ = process.Id;
                    _ = process.MainModule;
                    _ = process.MainWindowHandle;
                    _ = process.MainWindowTitle;
                    _ = process.Modules;
                    _ = process.NonpagedSystemMemorySize64;
                    _ = process.PagedMemorySize64;
                    _ = process.PagedSystemMemorySize64;
                    _ = process.PeakPagedMemorySize64;
                    _ = process.PeakVirtualMemorySize64;
                    _ = process.PeakWorkingSet64;
                    _ = process.PriorityBoostEnabled;
                    _ = process.PriorityClass;
                    _ = process.PrivateMemorySize64;
                    _ = process.ProcessorAffinity;
                    _ = process.Responding;
                    _ = process.SessionId;
                    _ = process.StartInfo;
                    _ = process.StartTime;
                    _ = process.Threads;
                    _ = process.TotalProcessorTime;
                    _ = process.UserProcessorTime;
                    _ = process.VirtualMemorySize64;
                    _ = process.WorkingSet64;
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 31).ToArray());
    }
}
