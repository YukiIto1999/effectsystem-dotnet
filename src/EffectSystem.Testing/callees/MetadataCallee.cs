using System.Reflection.Metadata;

namespace EffectSystem.Testing.Callees;

/// <summary>解決済み metadata callee</summary>
/// <param name="DeclaringType">宣言型の metadata 情報</param>
/// <param name="Member">metadata member 名</param>
/// <param name="OpCode">callee を参照した IL opcode</param>
/// <param name="Origin">参照元の型と method</param>
/// <param name="DecodeFailure">呼び出し先を静的な許可リストと照合できない解析エラー</param>
internal sealed record MetadataCallee(
    MetadataDeclaringType DeclaringType,
    string Member,
    ILOpCode OpCode,
    string Origin,
    string? DecodeFailure = null
)
{
    /// <summary>安定した違反表示</summary>
    /// <value>型、opcode、参照元、member を含む表示</value>
    internal string Display =>
        DecodeFailure ?? $"{DeclaringType.Canonical} [{OpCode}] <- {Origin}: {Member}";

    /// <summary>呼び出し先を静的に特定できなかった結果の生成</summary>
    /// <param name="origin">失敗した method または artifact</param>
    /// <param name="detail">安定化した失敗理由</param>
    /// <returns>常に違反として扱う callee</returns>
    internal static MetadataCallee Failure(string origin, string detail) =>
        new(
            new MetadataDeclaringType("", "!!IL-VIOLATION", "!!IL", Unresolved: true),
            "!!member",
            default,
            origin,
            $"!!IL-VIOLATION [DecodeFailure] <- {origin}: {detail}"
        );
}
