using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>ネットワークを介して外部と通信するメソッドの判定</summary>
/// <remarks>
/// Stream、Socket を返すメソッド(GetRequestStream、ReadAsStream、Accept、GetStream、AcceptSocket など)は、
/// 戻り値の型で OS resource の取得として判定するので、ここに挙げない
/// </remarks>
internal static class ExternalCommunicationEffectClassifier
{
    /// <summary>HTTP 要求を送信するメソッド名の型</summary>
    private static readonly MethodNamePattern HttpClientMethods = MethodNamePattern.Names(
        "CancelPendingRequests",
        "DeleteAsync",
        "GetAsync",
        "GetByteArrayAsync",
        "GetStreamAsync",
        "GetStringAsync",
        "PatchAsync",
        "PostAsync",
        "PutAsync",
        "Send",
        "SendAsync"
    );

    /// <summary>WebRequest 系の要求を送信するメソッド名の型</summary>
    private static readonly MethodNamePattern WebRequestMethods = MethodNamePattern.Names(
        "Create",
        "CreateHttp",
        "GetRequestStreamAsync",
        "GetResponse",
        "GetResponseAsync"
    );

    /// <summary>WebSocket 通信を実行するメソッド名の型</summary>
    private static readonly MethodNamePattern WebSocketMethods = MethodNamePattern.Names(
        "Abort",
        "CloseAsync",
        "CloseOutputAsync",
        "ConnectAsync",
        "ReceiveAsync",
        "SendAsync"
    );

    /// <summary>認証付き stream の通信を実行するメソッド名の型</summary>
    private static readonly MethodNamePattern AuthenticatedStreamMethods = new(
        ["NegotiateClientCertificateAsync", "ShutdownAsync"],
        ["Authenticate"]
    );

    /// <summary>宣言型の完全名ごとの外部通信メソッド名の型</summary>
    private static readonly ImmutableDictionary<string, MethodNamePattern> MethodPatterns =
        // 型引数は推論に任せない。変異で引数が `c ? [] : [...]` になると推論できず compile が落ちる
        ImmutableDictionary.CreateRange<string, MethodNamePattern>(
            StringComparer.Ordinal,
            [
                Entry("System.Console", MethodNamePattern.Prefixes("Read", "Write")),
                Entry("System.Net.Dns", new MethodNamePattern(["Resolve"], ["GetHost"])),
                Entry("System.Net.Http.HttpClient", HttpClientMethods),
                Entry("System.Net.Http.HttpMessageInvoker", HttpClientMethods),
                Entry(
                    "System.Net.Http.HttpContent",
                    MethodNamePattern.Names(
                        "CopyTo",
                        "CopyToAsync",
                        "LoadIntoBufferAsync",
                        "ReadAsByteArrayAsync",
                        "ReadAsStreamAsync",
                        "ReadAsStringAsync"
                    )
                ),
                Entry(
                    "System.Net.Http.Json.HttpClientJsonExtensions",
                    MethodNamePattern.Names(
                        "DeleteFromJsonAsync",
                        "GetFromJsonAsAsyncEnumerable",
                        "GetFromJsonAsync",
                        "PatchAsJsonAsync",
                        "PostAsJsonAsync",
                        "PutAsJsonAsync"
                    )
                ),
                Entry("System.Net.WebRequest", WebRequestMethods),
                Entry("System.Net.HttpWebRequest", WebRequestMethods),
                Entry("System.Net.FtpWebRequest", WebRequestMethods),
                Entry(
                    "System.Net.WebClient",
                    MethodNamePattern.Prefixes("Download", "Open", "Upload")
                ),
                Entry(
                    "System.Net.Sockets.Socket",
                    MethodNamePattern.Names(
                        "AcceptAsync",
                        "Bind",
                        "Connect",
                        "ConnectAsync",
                        "Disconnect",
                        "DisconnectAsync",
                        "Listen",
                        "Poll",
                        "Receive",
                        "ReceiveAsync",
                        "ReceiveFrom",
                        "ReceiveFromAsync",
                        "ReceiveMessageFrom",
                        "ReceiveMessageFromAsync",
                        "Select",
                        "Send",
                        "SendAsync",
                        "SendFile",
                        "SendFileAsync",
                        "SendTo",
                        "SendToAsync",
                        "Shutdown"
                    )
                ),
                Entry(
                    "System.Net.Sockets.TcpClient",
                    MethodNamePattern.Names("Connect", "ConnectAsync")
                ),
                Entry(
                    "System.Net.Sockets.TcpListener",
                    MethodNamePattern.Names(
                        "AcceptSocketAsync",
                        "AcceptTcpClient",
                        "AcceptTcpClientAsync",
                        "Start",
                        "Stop"
                    )
                ),
                Entry(
                    "System.Net.Sockets.UdpClient",
                    new MethodNamePattern(["Connect"], ["Receive", "Send"])
                ),
                Entry("System.Net.NetworkInformation.Ping", MethodNamePattern.Prefixes("Send")),
                Entry("System.Net.WebSockets.WebSocket", WebSocketMethods),
                Entry("System.Net.WebSockets.ClientWebSocket", WebSocketMethods),
                Entry("System.Net.Security.SslStream", AuthenticatedStreamMethods),
                Entry("System.Net.Security.NegotiateStream", AuthenticatedStreamMethods),
                Entry(
                    "System.Net.HttpListener",
                    MethodNamePattern.Names(
                        "Abort",
                        "Close",
                        "GetContext",
                        "GetContextAsync",
                        "Start",
                        "Stop"
                    )
                ),
                Entry(
                    "System.Net.HttpListenerContext",
                    MethodNamePattern.Names("AcceptWebSocketAsync")
                ),
                Entry(
                    "System.Net.HttpListenerResponse",
                    MethodNamePattern.Names("Abort", "Close", "Redirect")
                ),
                Entry(
                    "System.Net.Mail.SmtpClient",
                    MethodNamePattern.Names("Send", "SendAsync", "SendMailAsync")
                ),
            ]
        );

    /// <summary>メソッドが外部通信を実行するかの判定</summary>
    /// <param name="type">宣言型の完全名</param>
    /// <param name="name">メソッド名</param>
    /// <returns>外部通信を実行するなら true</returns>
    internal static bool IsMethod(string type, string name) =>
        MethodPatterns.TryGetValue(type, out var pattern) && pattern.Matches(name);

    /// <summary>宣言型の完全名とメソッド名の型の組の構築</summary>
    /// <param name="type">宣言型の完全名</param>
    /// <param name="pattern">外部通信を実行するメソッド名の型</param>
    /// <returns>宣言型の完全名からメソッド名の型への組</returns>
    private static KeyValuePair<string, MethodNamePattern> Entry(
        string type,
        MethodNamePattern pattern
    ) => new(type, pattern);

    /// <summary>プロパティが外部通信 stream を公開するかの判定</summary>
    /// <param name="type">宣言型の完全名</param>
    /// <param name="name">プロパティ名</param>
    /// <returns>外部通信 stream を公開するなら true</returns>
    internal static bool IsProperty(string type, string name) =>
        type == "System.Console" && (name == "Error" || name == "In" || name == "Out");

    /// <summary>構築が通信資源を取得する型かの判定</summary>
    /// <remarks>Socket の構築は Socket への派生で <see cref="OsResourceAcquisitionClassifier"/> が判定する</remarks>
    /// <param name="type">構築対象型の完全名</param>
    /// <returns>通信資源を取得する型なら true</returns>
    internal static bool IsConstruction(string? type) =>
        type == "System.Net.Http.HttpClient"
        || type == "System.Net.Sockets.TcpClient"
        || type == "System.Net.Sockets.TcpListener"
        || type == "System.Net.Sockets.UdpClient"
        || type == "System.Net.NetworkInformation.Ping"
        || type == "System.Net.WebSockets.ClientWebSocket";
}
