using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>ファイルシステムとして掲げた FileSystemInfo 系と stream の member 一覧の原始効果診断</summary>
public sealed class Effsys001StreamCatalogTests
{
    /// <summary>掲げた FileInfo、DirectoryInfo、FileSystemInfo の全 method への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_file_system_info_method()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class InfoMethods
            {
                internal static void File(System.IO.FileInfo f, string p)
                {
                    _ = f.CopyTo(p);
                    f.Decrypt();
                    f.Delete();
                    f.Encrypt();
                    f.MoveTo(p);
                    _ = f.Replace(p, p);
                    f.CreateAsSymbolicLink(p);
                    _ = f.ResolveLinkTarget(true);
                }

                internal static void Directory(System.IO.DirectoryInfo d, string p)
                {
                    d.Create();
                    _ = d.CreateSubdirectory(p);
                    d.Delete();
                    _ = d.EnumerateDirectories();
                    _ = d.EnumerateFiles();
                    _ = d.EnumerateFileSystemInfos();
                    _ = d.GetDirectories();
                    _ = d.GetFiles();
                    _ = d.GetFileSystemInfos();
                    d.MoveTo(p);
                }

                internal static void Info(System.IO.FileSystemInfo i, string p)
                {
                    i.CreateAsSymbolicLink(p);
                    i.Refresh();
                    _ = i.ResolveLinkTarget(true);
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 8 + 10 + 3).ToArray());
    }

    /// <summary>掲げた Stream、StreamReader、StreamWriter の全 method への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_stream_method()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class StreamMethods
            {
                internal static void Stream(System.IO.Stream s, byte[] b)
                {
                    s.CopyTo(s);
                    _ = s.CopyToAsync(s);
                    s.Flush();
                    _ = s.FlushAsync();
                    _ = s.Read(b, 0, 1);
                    _ = s.ReadAsync(b, 0, 1);
                    _ = s.ReadAtLeast(b, 1);
                    _ = s.ReadAtLeastAsync(b, 1);
                    _ = s.ReadByte();
                    s.ReadExactly(b);
                    _ = s.ReadExactlyAsync(b);
                    _ = s.Seek(0, System.IO.SeekOrigin.Begin);
                    s.SetLength(0);
                    s.Write(b, 0, 1);
                    _ = s.WriteAsync(b, 0, 1);
                    s.WriteByte(0);
                }

                internal static void Reader(System.IO.StreamReader r, char[] c)
                {
                    _ = r.Peek();
                    _ = r.Read();
                    _ = r.ReadAsync(c, 0, 1);
                    _ = r.ReadBlock(c, 0, 1);
                    _ = r.ReadBlockAsync(c, 0, 1);
                    _ = r.ReadLine();
                    _ = r.ReadLineAsync();
                    _ = r.ReadToEnd();
                    _ = r.ReadToEndAsync();
                }

                internal static void Writer(System.IO.StreamWriter w)
                {
                    w.Flush();
                    _ = w.FlushAsync();
                    w.Write("x");
                    _ = w.WriteAsync("x");
                    w.WriteLine("x");
                    _ = w.WriteLineAsync("x");
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 16 + 9 + 6).ToArray());
    }

    /// <summary>掲げた FileSystemInfo、FileInfo の全 property への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_file_system_info_property()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class InfoProperties
            {
                internal static void Info(System.IO.FileSystemInfo i, System.IO.FileInfo f)
                {
                    _ = i.Attributes;
                    _ = i.CreationTime;
                    _ = i.CreationTimeUtc;
                    _ = i.Exists;
                    _ = i.LastAccessTime;
                    _ = i.LastAccessTimeUtc;
                    _ = i.LastWriteTime;
                    _ = i.LastWriteTimeUtc;
                    _ = i.LinkTarget;
                    _ = i.UnixFileMode;
                    _ = f.IsReadOnly;
                    _ = f.Length;
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 10 + 2).ToArray());
    }
}
