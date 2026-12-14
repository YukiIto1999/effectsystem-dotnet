using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>外部通信として掲げた method 一覧の原始効果診断</summary>
public sealed class Effsys001ExternalCommunicationCatalogTests
{
    /// <summary>掲げた HttpClient、HttpMessageInvoker、WebRequest の全 method への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_http_client_and_web_request_method()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class Http
            {
                internal static void Client(
                    System.Net.Http.HttpClient client,
                    System.Net.Http.HttpMessageInvoker invoker,
                    System.Net.Http.HttpRequestMessage request,
                    System.Net.Http.HttpContent content)
                {
                    client.CancelPendingRequests();
                    _ = client.DeleteAsync("https://example.test");
                    _ = client.GetAsync("https://example.test");
                    _ = client.GetByteArrayAsync("https://example.test");
                    _ = client.GetStreamAsync("https://example.test");
                    _ = client.GetStringAsync("https://example.test");
                    _ = client.PatchAsync("https://example.test", content);
                    _ = client.PostAsync("https://example.test", content);
                    _ = client.PutAsync("https://example.test", content);
                    _ = client.Send(request);
                    _ = client.SendAsync(request);
                    _ = invoker.Send(request, default);
                    _ = invoker.SendAsync(request, default);
                }

                internal static void Request(System.Net.WebRequest request)
                {
                    _ = System.Net.WebRequest.Create("https://example.test");
                    _ = System.Net.WebRequest.CreateHttp("https://example.test");
                    _ = request.GetRequestStream();
                    _ = request.GetRequestStreamAsync();
                    _ = request.GetResponse();
                    _ = request.GetResponseAsync();
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 11 + 2 + 6).ToArray());
    }

    /// <summary>掲げた WebSocket、SslStream、Console、Dns の全 method への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_socket_stream_console_and_dns_method()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class Channels
            {
                internal static void WebSocket(
                    System.Net.WebSockets.WebSocket socket,
                    System.Net.WebSockets.ClientWebSocket client,
                    System.ArraySegment<byte> buffer)
                {
                    socket.Abort();
                    _ = socket.CloseAsync(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, "done", default);
                    _ = socket.CloseOutputAsync(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, "done", default);
                    _ = socket.ReceiveAsync(buffer, default);
                    _ = socket.SendAsync(buffer, System.Net.WebSockets.WebSocketMessageType.Binary, true, default);
                    _ = client.ConnectAsync(new System.Uri("wss://example.test"), default);
                }

                internal static void Secure(System.Net.Security.SslStream stream)
                {
                    _ = stream.NegotiateClientCertificateAsync();
                    _ = stream.ShutdownAsync();
                    stream.AuthenticateAsClient("example.test");
                }

                internal static void Console()
                {
                    _ = System.Console.ReadLine();
                    System.Console.Write("value");
                }

                internal static void Dns()
                {
                    _ = System.Net.Dns.Resolve("example.test");
                    _ = System.Net.Dns.GetHostEntry("example.test");
                    _ = System.Net.Dns.GetHostAddresses("example.test");
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 6 + 3 + 2 + 3).ToArray());
    }
}
