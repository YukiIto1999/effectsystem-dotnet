using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>ファイルシステム状態参照の原始効果診断</summary>
public sealed class Effsys001FileSystemStateTests
{
    /// <summary>純粋核の file system 操作に対する EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_file_system_info_primitive_effects_in_pure_layers()
    {
        var diagnostics = await RunAnalyzer("""
            namespace Probe.Domain;

            internal static class PrimitiveEffects
            {
                internal static void DeleteFile(string path) => new System.IO.FileInfo(path).Delete();

                internal static string ReadFile(string path) => System.IO.File.ReadAllText(path);

                internal static string CreateTempFile() => System.IO.Path.GetTempFileName();

                internal static System.IO.DirectoryInfo CreateDirectory(string path) =>
                    new System.IO.DirectoryInfo(path).CreateSubdirectory("child");
            }
            """);

        await AssertIds(
            diagnostics,
            "EFFSYS001", "EFFSYS001", "EFFSYS001", "EFFSYS001", "EFFSYS001", "EFFSYS001");
    }

    /// <summary>純粋核の file system 状態 property に対する EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_file_system_state_properties_in_pure_layers()
    {
        var diagnostics = await RunAnalyzer("""
            namespace Probe.Domain
            {
                internal static class FileState
                {
                    internal static long Length(System.IO.FileInfo file) => file.Length;
                    internal static bool Exists(System.IO.FileInfo file) => file.Exists;
                    internal static System.DateTime CreationTime(System.IO.FileInfo file) => file.CreationTime;
                    internal static System.DateTime LastWriteTime(System.IO.FileInfo file) => file.LastWriteTime;
                    internal static System.IO.FileAttributes Attributes(System.IO.FileInfo file) => file.Attributes;
                    internal static bool IsReadOnly(System.IO.FileInfo file) => file.IsReadOnly;
                }
            }

            namespace Probe.Application
            {
                internal static class DirectoryState
                {
                    internal static bool Exists(System.IO.DirectoryInfo directory) => directory.Exists;
                    internal static System.DateTime CreationTime(System.IO.DirectoryInfo directory) => directory.CreationTime;
                    internal static System.DateTime LastWriteTime(System.IO.DirectoryInfo directory) => directory.LastWriteTime;
                    internal static System.IO.FileAttributes Attributes(System.IO.DirectoryInfo directory) => directory.Attributes;
                }
            }
            """);

        await AssertIds(
            diagnostics,
            "EFFSYS001", "EFFSYS001", "EFFSYS001", "EFFSYS001", "EFFSYS001",
            "EFFSYS001", "EFFSYS001", "EFFSYS001", "EFFSYS001", "EFFSYS001");
    }

    /// <summary>path 導出 property に対する EFFSYS001 非発火</summary>
    [Test]
    public async Task Effsys001_does_not_detect_path_derived_file_system_info_properties_in_pure_layers()
    {
        var diagnostics = await RunAnalyzer("""
            namespace Probe.Domain
            {
                internal static class FilePath
                {
                    internal static string Name(System.IO.FileInfo file) => file.Name;
                    internal static string FullName(System.IO.FileInfo file) => file.FullName;
                    internal static string Extension(System.IO.FileInfo file) => file.Extension;
                    internal static string? DirectoryName(System.IO.FileInfo file) => file.DirectoryName;
                }
            }

            namespace Probe.Application
            {
                internal static class DirectoryPath
                {
                    internal static string Name(System.IO.DirectoryInfo directory) => directory.Name;
                    internal static string FullName(System.IO.DirectoryInfo directory) => directory.FullName;
                    internal static string Extension(System.IO.DirectoryInfo directory) => directory.Extension;
                }
            }
            """);

        await AssertIds(diagnostics);
    }
}
