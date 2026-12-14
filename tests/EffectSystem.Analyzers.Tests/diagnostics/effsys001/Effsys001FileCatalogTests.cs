using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>ファイルシステムとして掲げた File、Directory、Path の method 一覧の原始効果診断</summary>
public sealed class Effsys001FileCatalogTests
{
    /// <summary>掲げた File の全 method への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_file_method()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class FileMethods
            {
                internal static void Use(string p, byte[] b, string[] lines, System.DateTime d)
                {
                    System.IO.File.AppendAllLines(p, lines);
                    _ = System.IO.File.AppendAllLinesAsync(p, lines);
                    System.IO.File.AppendAllText(p, p);
                    _ = System.IO.File.AppendAllTextAsync(p, p);
                    System.IO.File.Copy(p, p);
                    _ = System.IO.File.CreateSymbolicLink(p, p);
                    System.IO.File.Decrypt(p);
                    System.IO.File.Delete(p);
                    System.IO.File.Encrypt(p);
                    _ = System.IO.File.Exists(p);
                    _ = System.IO.File.GetAttributes(p);
                    _ = System.IO.File.GetCreationTime(p);
                    _ = System.IO.File.GetCreationTimeUtc(p);
                    _ = System.IO.File.GetLastAccessTime(p);
                    _ = System.IO.File.GetLastAccessTimeUtc(p);
                    _ = System.IO.File.GetLastWriteTime(p);
                    _ = System.IO.File.GetLastWriteTimeUtc(p);
                    _ = System.IO.File.GetUnixFileMode(p);
                    System.IO.File.Move(p, p);
                    _ = System.IO.File.ReadAllBytes(p);
                    _ = System.IO.File.ReadAllBytesAsync(p);
                    _ = System.IO.File.ReadAllLines(p);
                    _ = System.IO.File.ReadAllLinesAsync(p);
                    _ = System.IO.File.ReadAllText(p);
                    _ = System.IO.File.ReadAllTextAsync(p);
                    _ = System.IO.File.ReadLines(p);
                    System.IO.File.Replace(p, p, p);
                    _ = System.IO.File.ResolveLinkTarget(p, true);
                    System.IO.File.SetAttributes(p, System.IO.FileAttributes.Normal);
                    System.IO.File.SetCreationTime(p, d);
                    System.IO.File.SetCreationTimeUtc(p, d);
                    System.IO.File.SetLastAccessTime(p, d);
                    System.IO.File.SetLastAccessTimeUtc(p, d);
                    System.IO.File.SetLastWriteTime(p, d);
                    System.IO.File.SetLastWriteTimeUtc(p, d);
                    System.IO.File.SetUnixFileMode(p, System.IO.UnixFileMode.UserRead);
                    System.IO.File.WriteAllBytes(p, b);
                    _ = System.IO.File.WriteAllBytesAsync(p, b);
                    System.IO.File.WriteAllLines(p, lines);
                    _ = System.IO.File.WriteAllLinesAsync(p, lines);
                    System.IO.File.WriteAllText(p, p);
                    _ = System.IO.File.WriteAllTextAsync(p, p);
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 42).ToArray());
    }

    /// <summary>掲げた Directory と Path の全 method への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_directory_and_path_method()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class DirectoryMethods
            {
                internal static void Directory(string p, System.DateTime d)
                {
                    _ = System.IO.Directory.CreateDirectory(p);
                    _ = System.IO.Directory.CreateTempSubdirectory();
                    System.IO.Directory.Delete(p);
                    _ = System.IO.Directory.EnumerateDirectories(p);
                    _ = System.IO.Directory.EnumerateFiles(p);
                    _ = System.IO.Directory.EnumerateFileSystemEntries(p);
                    _ = System.IO.Directory.Exists(p);
                    _ = System.IO.Directory.GetCreationTime(p);
                    _ = System.IO.Directory.GetCreationTimeUtc(p);
                    _ = System.IO.Directory.GetCurrentDirectory();
                    _ = System.IO.Directory.GetDirectories(p);
                    _ = System.IO.Directory.GetFiles(p);
                    _ = System.IO.Directory.GetFileSystemEntries(p);
                    _ = System.IO.Directory.GetLastAccessTime(p);
                    _ = System.IO.Directory.GetLastAccessTimeUtc(p);
                    _ = System.IO.Directory.GetLastWriteTime(p);
                    _ = System.IO.Directory.GetLastWriteTimeUtc(p);
                    _ = System.IO.Directory.GetLogicalDrives();
                    System.IO.Directory.Move(p, p);
                    _ = System.IO.Directory.ResolveLinkTarget(p, true);
                    System.IO.Directory.SetCreationTime(p, d);
                    System.IO.Directory.SetCreationTimeUtc(p, d);
                    System.IO.Directory.SetCurrentDirectory(p);
                    System.IO.Directory.SetLastAccessTime(p, d);
                    System.IO.Directory.SetLastAccessTimeUtc(p, d);
                    System.IO.Directory.SetLastWriteTime(p, d);
                    System.IO.Directory.SetLastWriteTimeUtc(p, d);
                }

                internal static void Path(string p)
                {
                    _ = System.IO.Path.GetTempFileName();
                    _ = System.IO.Path.GetRandomFileName();
                    _ = System.IO.Path.GetTempPath();
                    _ = System.IO.Path.GetFullPath(p);
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 27 + 4).ToArray());
    }

    /// <summary>基準 path を受け取り current directory を読まない GetFullPath への EFFSYS001 非発火</summary>
    [Test]
    public async Task Effsys001_does_not_detect_get_full_path_with_a_base_path()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class Paths
            {
                internal static string Resolve(string p) => System.IO.Path.GetFullPath(p, "/base");
            }
            """
        );

        await AssertIds(diagnostics);
    }

    /// <summary>名前の一覧に無い、stream や handle を返す File、FileInfo の method への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_file_methods_returning_a_stream_or_handle()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class Openers
            {
                internal static void Use(string p, System.IO.FileInfo f)
                {
                    _ = System.IO.File.Create(p);
                    _ = System.IO.File.Open(p, System.IO.FileMode.Open);
                    _ = System.IO.File.OpenHandle(p);
                    _ = System.IO.File.OpenRead(p);
                    _ = System.IO.File.OpenText(p);
                    _ = System.IO.File.OpenWrite(p);
                    _ = f.AppendText();
                    _ = f.Create();
                    _ = f.CreateText();
                    _ = f.Open(System.IO.FileMode.Open);
                    _ = f.OpenRead();
                    _ = f.OpenText();
                    _ = f.OpenWrite();
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 6 + 7).ToArray());
    }

    /// <summary>EFFSYS001 の message に出る method 名と property 名の表記</summary>
    [Test]
    public async Task Effsys001_message_names_the_method_with_parentheses_and_the_property_without()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class Names
            {
                internal static string Read(string p) => System.IO.File.ReadAllText(p);

                internal static System.DateTime Now() => System.DateTime.Now;
            }
            """
        );

        var messages = diagnostics
            .Where(candidate => candidate.Id == "EFFSYS001")
            .Select(candidate => candidate.GetMessage(System.Globalization.CultureInfo.InvariantCulture))
            .ToArray();
        await Assert.That(messages.Length).IsEqualTo(2);
        await Assert.That(messages.Count(message => message.Contains("System.IO.File.ReadAllText()"))).IsEqualTo(1);
        await Assert.That(messages.Count(message => message.Contains("System.DateTime.Now"))).IsEqualTo(1);
    }
}
