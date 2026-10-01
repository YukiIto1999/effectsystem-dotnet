using System;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>ネットワークを介して外部と通信するメソッドの判定</summary>
internal static class ExternalCommunicationEffectClassifier
{
    /// <summary>HTTP 要求を送信するメソッド名集合</summary>
    private static readonly ImmutableHashSet<string> HttpClientMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "CancelPendingRequests", "DeleteAsync", "GetAsync", "GetByteArrayAsync",
        "GetStreamAsync", "GetStringAsync", "PatchAsync", "PostAsync", "PutAsync",
        "Send", "SendAsync");

    /// <summary>HTTP content を外部 stream と交換するメソッド名集合</summary>
    private static readonly ImmutableHashSet<string> HttpContentMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "CopyTo", "CopyToAsync", "LoadIntoBufferAsync", "ReadAsByteArrayAsync",
        "ReadAsStream", "ReadAsStreamAsync", "ReadAsStringAsync");

    /// <summary>socket 通信状態を操作するメソッド名集合</summary>
    private static readonly ImmutableHashSet<string> SocketMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Accept", "AcceptAsync", "Bind", "Connect", "ConnectAsync", "Disconnect",
        "DisconnectAsync", "Listen", "Poll", "Receive", "ReceiveAsync", "ReceiveFrom",
        "ReceiveFromAsync", "ReceiveMessageFrom", "ReceiveMessageFromAsync", "Select",
        "Send", "SendAsync", "SendFile", "SendFileAsync", "SendTo", "SendToAsync",
        "Shutdown");

    /// <summary>WebSocket 通信を実行するメソッド名集合</summary>
    private static readonly ImmutableHashSet<string> WebSocketMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Abort", "CloseAsync", "CloseOutputAsync", "ConnectAsync", "ReceiveAsync",
        "SendAsync");

    /// <summary>メソッドが外部通信を実行するかの判定</summary>
    /// <param name="type">宣言型の完全名</param>
    /// <param name="name">メソッド名</param>
    /// <returns>外部通信を実行するなら true</returns>
    [SuppressMessage(
        "Critical Code Smell",
        "S3776",
        Justification = "基線台帳 docs/conformance-baseline.json の S3776-002(複雑さ 35)。外部通信 API の型名とメソッド名の対応を一つの論理式で列挙")]
    internal static bool IsMethod(string type, string name) =>
        (type == "System.Console" &&
            (name.StartsWith("Read", StringComparison.Ordinal) ||
             name.StartsWith("Write", StringComparison.Ordinal))) ||
        (type == "System.Net.Dns" &&
            (name.StartsWith("GetHost", StringComparison.Ordinal) || name == "Resolve")) ||
        ((type == "System.Net.Http.HttpClient" ||
          type == "System.Net.Http.HttpMessageInvoker") &&
            HttpClientMethods.Contains(name)) ||
        (type == "System.Net.Http.HttpContent" && HttpContentMethods.Contains(name)) ||
        (type == "System.Net.Http.Json.HttpClientJsonExtensions" &&
            (name == "DeleteFromJsonAsync" || name == "GetFromJsonAsAsyncEnumerable" ||
             name == "GetFromJsonAsync" || name == "PatchAsJsonAsync" ||
             name == "PostAsJsonAsync" || name == "PutAsJsonAsync")) ||
        ((type == "System.Net.WebRequest" || type == "System.Net.HttpWebRequest" ||
          type == "System.Net.FtpWebRequest") &&
            (name == "Create" || name == "CreateHttp" || name == "GetRequestStream" ||
             name == "GetRequestStreamAsync" || name == "GetResponse" ||
             name == "GetResponseAsync")) ||
        (type == "System.Net.WebClient" &&
            (name.StartsWith("Download", StringComparison.Ordinal) ||
             name.StartsWith("Open", StringComparison.Ordinal) ||
             name.StartsWith("Upload", StringComparison.Ordinal))) ||
        (type == "System.Net.Sockets.Socket" && SocketMethods.Contains(name)) ||
        (type == "System.Net.Sockets.TcpClient" &&
            (name == "Connect" || name == "ConnectAsync" || name == "GetStream")) ||
        (type == "System.Net.Sockets.TcpListener" &&
            (name == "AcceptSocket" || name == "AcceptSocketAsync" ||
             name == "AcceptTcpClient" || name == "AcceptTcpClientAsync" ||
             name == "Start" || name == "Stop")) ||
        (type == "System.Net.Sockets.UdpClient" &&
            (name == "Connect" || name.StartsWith("Receive", StringComparison.Ordinal) ||
             name.StartsWith("Send", StringComparison.Ordinal))) ||
        (type == "System.Net.NetworkInformation.Ping" &&
            name.StartsWith("Send", StringComparison.Ordinal)) ||
        ((type == "System.Net.WebSockets.WebSocket" ||
          type == "System.Net.WebSockets.ClientWebSocket") &&
            WebSocketMethods.Contains(name)) ||
        ((type == "System.Net.Security.SslStream" ||
          type == "System.Net.Security.NegotiateStream") &&
            (name.StartsWith("Authenticate", StringComparison.Ordinal) ||
             name == "NegotiateClientCertificateAsync" || name == "ShutdownAsync")) ||
        (type == "System.Net.HttpListener" &&
            (name == "Abort" || name == "Close" || name == "GetContext" ||
             name == "GetContextAsync" || name == "Start" || name == "Stop")) ||
        (type == "System.Net.HttpListenerContext" && name == "AcceptWebSocketAsync") ||
        (type == "System.Net.HttpListenerResponse" &&
            (name == "Abort" || name == "Close" || name == "Redirect")) ||
        (type == "System.Net.Mail.SmtpClient" &&
            (name == "Send" || name == "SendAsync" || name == "SendMailAsync"));

    /// <summary>プロパティが外部通信 stream を公開するかの判定</summary>
    /// <param name="type">宣言型の完全名</param>
    /// <param name="name">プロパティ名</param>
    /// <returns>外部通信 stream を公開するなら true</returns>
    internal static bool IsProperty(string type, string name) =>
        type == "System.Console" && (name == "Error" || name == "In" || name == "Out");

    /// <summary>構築が通信資源を取得する型かの判定</summary>
    /// <param name="type">構築対象型の完全名</param>
    /// <returns>通信資源を取得する型なら true</returns>
    internal static bool IsConstruction(string? type) =>
        type == "System.Net.Http.HttpClient" ||
        type == "System.Net.Sockets.Socket" ||
        type == "System.Net.Sockets.TcpClient" ||
        type == "System.Net.Sockets.TcpListener" ||
        type == "System.Net.Sockets.UdpClient" ||
        type == "System.Net.NetworkInformation.Ping" ||
        type == "System.Net.WebSockets.ClientWebSocket";
}
