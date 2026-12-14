using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>adapter 境界における原始効果診断</summary>
public sealed class Effsys001LayerScopeTests
{
    /// <summary>adapter namespace の原始効果に対する EFFSYS001 非発火</summary>
    [Test]
    public async Task Effsys001_does_not_detect_pure_apis_or_primitive_effects_in_adapters()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain
            {
                internal static class PureValues
                {
                    internal static string Path(string left, string right) => System.IO.Path.Combine(left, right);
                    internal static System.Uri Uri(string value) => new(value);
                    internal static System.Net.Http.HttpRequestMessage Request() => new();
                    internal static System.IO.MemoryStream Buffer() => new();
                }
            }

            namespace Probe.Infrastructure
            {
                internal static class PrimitiveEffects
                {
                    internal static string ReadFile() => System.IO.File.ReadAllText("input.txt");
                    internal static void DeleteFile(string path) => new System.IO.FileInfo(path).Delete();
                    internal static System.IO.DirectoryInfo CreateDirectory(string path) =>
                        new System.IO.DirectoryInfo(path).CreateSubdirectory("child");
                    internal static System.Net.Http.HttpClient Client() => new();
                    internal static System.Net.Sockets.Socket Socket() =>
                        new(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp);
                    internal static int SendSocket(System.Net.Sockets.Socket socket, byte[] buffer) =>
                        socket.Send(buffer);
                    internal static System.Net.Sockets.TcpClient TcpClient() => new();
                    internal static void Connect(System.Net.Sockets.TcpClient client) =>
                        client.Connect("example.test", 443);
                    internal static string? ReadEnvironment() => System.Environment.GetEnvironmentVariable("SETTING");
                }
            }

            namespace Probe.Composition
            {
                internal static class PrimitiveEffects
                {
                    internal static void DeleteFile(string path) => new System.IO.FileInfo(path).Delete();
                    internal static int SendSocket(System.Net.Sockets.Socket socket, byte[] buffer) =>
                        socket.Send(buffer);
                }
            }
            """
        );

        await AssertIds(diagnostics);
    }
}
