using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>socket 通信として掲げた method 一覧の原始効果診断</summary>
public sealed class Effsys001SocketCatalogTests
{
    /// <summary>掲げた Socket の全 method への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_socket_method()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class Sockets
            {
                internal static void Use(
                    System.Net.Sockets.Socket socket,
                    System.Net.EndPoint endPoint,
                    System.Collections.IList list,
                    byte[] bytes,
                    System.Memory<byte> memory)
                {
                    var flags = System.Net.Sockets.SocketFlags.None;
                    _ = socket.AcceptAsync();
                    socket.Bind(endPoint);
                    socket.Connect(endPoint);
                    _ = socket.ConnectAsync(endPoint);
                    socket.Disconnect(true);
                    _ = socket.DisconnectAsync(true);
                    socket.Listen();
                    _ = socket.Poll(0, System.Net.Sockets.SelectMode.SelectRead);
                    _ = socket.Receive(bytes);
                    _ = socket.ReceiveAsync(memory);
                    _ = socket.ReceiveFrom(bytes, ref endPoint);
                    _ = socket.ReceiveFromAsync(memory, endPoint);
                    _ = socket.ReceiveMessageFrom(bytes, 0, bytes.Length, ref flags, ref endPoint, out _);
                    _ = socket.ReceiveMessageFromAsync(memory, endPoint);
                    System.Net.Sockets.Socket.Select(list, list, list, 0);
                    _ = socket.Send(bytes);
                    _ = socket.SendAsync(memory);
                    socket.SendFile("payload");
                    _ = socket.SendFileAsync("payload");
                    _ = socket.SendTo(bytes, endPoint);
                    _ = socket.SendToAsync(memory, endPoint);
                    socket.Shutdown(System.Net.Sockets.SocketShutdown.Both);
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 22).ToArray());
    }

    /// <summary>掲げた TcpClient、TcpListener、UdpClient、Ping の全 method への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_tcp_udp_and_ping_method()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class Clients
            {
                internal static void Use(
                    System.Net.Sockets.TcpClient tcp,
                    System.Net.Sockets.TcpListener listener,
                    System.Net.Sockets.UdpClient udp,
                    System.Net.NetworkInformation.Ping ping,
                    byte[] bytes)
                {
                    tcp.Connect("example.test", 80);
                    _ = tcp.ConnectAsync("example.test", 80);
                    _ = listener.AcceptSocketAsync();
                    _ = listener.AcceptTcpClient();
                    _ = listener.AcceptTcpClientAsync();
                    listener.Start();
                    listener.Stop();
                    System.Net.IPEndPoint? remote = null;
                    udp.Connect("example.test", 80);
                    _ = udp.Receive(ref remote);
                    _ = udp.ReceiveAsync();
                    _ = udp.Send(bytes, bytes.Length);
                    _ = udp.SendAsync(bytes, bytes.Length);
                    _ = ping.Send("example.test");
                    _ = ping.SendPingAsync("example.test");
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 2 + 5 + 5 + 2).ToArray());
    }
}
