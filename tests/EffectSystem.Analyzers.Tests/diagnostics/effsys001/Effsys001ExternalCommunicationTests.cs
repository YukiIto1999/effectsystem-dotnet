using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>外部通信 API の原始効果診断</summary>
public sealed class Effsys001ExternalCommunicationTests
{
    /// <summary>Console の標準 stream と、掲げた通信資源の構築への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_console_streams_and_every_listed_communication_construction()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class CommunicationResources
            {
                internal static void Streams()
                {
                    _ = System.Console.Error;
                    _ = System.Console.In;
                    _ = System.Console.Out;
                }

                internal static void Constructions()
                {
                    _ = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
                    _ = new System.Net.Sockets.UdpClient();
                    _ = new System.Net.NetworkInformation.Ping();
                    _ = new System.Net.WebSockets.ClientWebSocket();
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 3 + 4).ToArray());
    }

    /// <summary>Console の stream の名前でも別の型の property への EFFSYS001 非発火</summary>
    [Test]
    public async Task Effsys001_requires_console_for_standard_stream_property_names()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal sealed class Lookalike
            {
                internal string Error => "";
                internal string In => "";
                internal string Out => "";
            }

            internal static class LookalikeMembers
            {
                internal static void Use(Lookalike lookalike)
                {
                    _ = lookalike.Error;
                    _ = lookalike.In;
                    _ = lookalike.Out;
                }
            }
            """
        );

        await AssertIds(diagnostics);
    }

    /// <summary>外部通信 API 利用に対する EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_external_communication_primitive_effects()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class PrimitiveEffects
            {
                internal static System.Net.Http.HttpClient Client() => new();

                internal static System.Threading.Tasks.Task<System.Net.Http.HttpResponseMessage> Send(
                    System.Net.Http.HttpClient client,
                    System.Net.Http.HttpRequestMessage request) => client.SendAsync(request);

                internal static System.Threading.Tasks.Task<System.Net.IPAddress[]> Resolve() =>
                    System.Net.Dns.GetHostAddressesAsync("example.test");

                internal static System.Threading.Tasks.Task Authenticate(System.Net.Security.SslStream stream) =>
                    stream.AuthenticateAsClientAsync("example.test");

                internal static System.Threading.Tasks.Task<System.Net.HttpListenerContext> Accept(
                    System.Net.HttpListener listener) => listener.GetContextAsync();

                internal static System.Threading.Tasks.Task SendMail(
                    System.Net.Mail.SmtpClient client,
                    System.Net.Mail.MailMessage message) => client.SendMailAsync(message);

                internal static System.Net.Sockets.Socket Socket() =>
                    new(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp);

                internal static int SendSocket(System.Net.Sockets.Socket socket, byte[] buffer) =>
                    socket.Send(buffer);

                internal static System.Net.Sockets.TcpClient TcpClient() => new();

                internal static void Connect(System.Net.Sockets.TcpClient client) =>
                    client.Connect("example.test", 443);
            }
            """
        );

        await AssertIds(
            diagnostics,
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001"
        );
    }
}
