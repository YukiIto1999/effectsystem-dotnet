using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Scanning;

/// <summary>純粋核 source 走査で検出した終端規則違反</summary>
internal sealed record PureCoreSourceViolation
{
    /// <summary>終端規則違反の構築</summary>
    /// <param name="relativePath">repository 相対の source path</param>
    /// <param name="line">1 から始まる source 行番号</param>
    /// <param name="spanStart">source 内の開始位置</param>
    /// <param name="primitive">検出した API または primitive</param>
    private PureCoreSourceViolation(
        string relativePath,
        int line,
        int spanStart,
        string primitive)
    {
        RelativePath = relativePath;
        Line = line;
        SpanStart = spanStart;
        Primitive = primitive;
    }

    /// <summary>repository 相対の source path</summary>
    internal string RelativePath { get; }

    /// <summary>1 から始まる source 行番号</summary>
    internal int Line { get; }

    /// <summary>source 内の開始位置</summary>
    internal int SpanStart { get; }

    /// <summary>検出した終端 primitive</summary>
    internal string Primitive { get; }

    /// <summary>公開 API が返す違反表示</summary>
    internal string Display => $"{RelativePath}:{Line}: {Primitive}";

    /// <summary>構文 node を anchor とする違反の生成</summary>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <param name="tree">違反を含む構文木</param>
    /// <param name="node">違反位置を示す構文 node</param>
    /// <param name="primitive">検出した API または primitive</param>
    /// <returns>source 位置を保持する違反</returns>
    internal static PureCoreSourceViolation At(
        PureCoreSourceScan scan,
        SyntaxTree tree,
        SyntaxNode node,
        string primitive) =>
        At(scan, tree, node.GetLocation(), primitive);

    /// <summary>構文 token を anchor とする違反の生成</summary>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <param name="tree">違反を含む構文木</param>
    /// <param name="token">違反位置を示す構文 token</param>
    /// <param name="primitive">検出した API または primitive</param>
    /// <returns>source 位置を保持する違反</returns>
    internal static PureCoreSourceViolation At(
        PureCoreSourceScan scan,
        SyntaxTree tree,
        SyntaxToken token,
        string primitive) =>
        At(scan, tree, token.GetLocation(), primitive);

    /// <summary>source location を anchor とする違反の生成</summary>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <param name="tree">違反を含む構文木</param>
    /// <param name="location">違反位置を示す source location</param>
    /// <param name="primitive">検出した API または primitive</param>
    /// <returns>repository 相対位置を保持する違反</returns>
    internal static PureCoreSourceViolation At(
        PureCoreSourceScan scan,
        SyntaxTree tree,
        Location location,
        string primitive)
    {
        var relativePath = Path.GetRelativePath(
                Path.GetFullPath(scan.RepoRoot),
                Path.GetFullPath(tree.FilePath))
            .Replace('\\', '/');
        var line = location.GetLineSpan().StartLinePosition.Line + 1;
        return new PureCoreSourceViolation(
            relativePath,
            line,
            location.SourceSpan.Start,
            primitive);
    }

    /// <summary>違反表示の重複除去済み安定列</summary>
    /// <param name="violations">安定化する終端規則違反</param>
    /// <returns>表示 identity で重複を除いた序数順の表示</returns>
    internal static IReadOnlyList<string> StableDisplays(
        IEnumerable<PureCoreSourceViolation> violations) =>
        violations
            .Select(violation => violation.Display)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
}
