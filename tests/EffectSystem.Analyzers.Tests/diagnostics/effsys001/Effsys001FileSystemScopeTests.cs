using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>ファイルシステム診断範囲の境界検証</summary>
public sealed class Effsys001FileSystemScopeTests
{
    /// <summary>独自 FileSystemInfo 派生 property に対する EFFSYS001 非発火</summary>
    [Test]
    public async Task Effsys001_does_not_detect_custom_file_system_info_properties_with_allowlisted_names()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal sealed class CustomFileSystemInfo : System.IO.FileSystemInfo
            {
                public override string Name => "custom";
                public override bool Exists => false;
                public override void Delete() { }
                public new string? LinkTarget => null;
            }

            internal static class CustomFileSystemState
            {
                internal static string? LinkTarget(CustomFileSystemInfo info) => info.LinkTarget;
                internal static bool Exists(CustomFileSystemInfo info) => info.Exists;
            }
            """
        );

        await AssertIds(diagnostics);
    }

    /// <summary>infrastructure の file system 状態参照に対する EFFSYS001 非発火</summary>
    [Test]
    public async Task Effsys001_does_not_detect_file_system_state_properties_in_infrastructure()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Infrastructure;

            internal static class FileSystemState
            {
                internal static long Length(System.IO.FileInfo file) => file.Length;
                internal static bool FileExists(System.IO.FileInfo file) => file.Exists;
                internal static System.DateTime FileCreationTime(System.IO.FileInfo file) => file.CreationTime;
                internal static System.DateTime FileLastWriteTime(System.IO.FileInfo file) => file.LastWriteTime;
                internal static System.IO.FileAttributes FileAttributes(System.IO.FileInfo file) => file.Attributes;
                internal static bool IsReadOnly(System.IO.FileInfo file) => file.IsReadOnly;
                internal static bool DirectoryExists(System.IO.DirectoryInfo directory) => directory.Exists;
                internal static System.DateTime DirectoryCreationTime(System.IO.DirectoryInfo directory) => directory.CreationTime;
                internal static System.DateTime DirectoryLastWriteTime(System.IO.DirectoryInfo directory) => directory.LastWriteTime;
                internal static System.IO.FileAttributes DirectoryAttributes(System.IO.DirectoryInfo directory) => directory.Attributes;
            }
            """
        );

        await AssertIds(diagnostics);
    }
}
