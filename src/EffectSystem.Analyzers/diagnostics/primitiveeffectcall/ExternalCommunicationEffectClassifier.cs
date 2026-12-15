namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>ネットワークを介して外部と通信するメソッドの判定</summary>
/// <remarks>
/// Stream、Socket を返すメソッド(GetRequestStream、ReadAsStream、Accept、GetStream、AcceptSocket など)は、
/// 戻り値の型で OS resource の取得として判定するので、ここに挙げない
/// </remarks>
internal static class ExternalCommunicationEffectClassifier
{
    /// <summary>メソッドが外部通信を実行するかの判定</summary>
    /// <param name="type">宣言型の完全名</param>
    /// <param name="name">メソッド名</param>
    /// <returns>外部通信を実行するなら true</returns>
    internal static bool IsMethod(string type, string name) =>
        ExternalCommunicationMethodPatterns.ByType.TryGetValue(type, out var pattern)
        && pattern.Matches(name);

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
