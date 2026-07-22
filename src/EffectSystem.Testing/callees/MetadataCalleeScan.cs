using System.Collections.Frozen;
using System.Collections.ObjectModel;

namespace EffectSystem.Testing.Callees;

/// <summary>metadata callee の走査指定</summary>
public sealed record MetadataCalleeScan
{
    /// <summary>metadata callee の走査指定の構築</summary>
    /// <param name="artifactPaths">走査する出荷 assembly のファイルパス</param>
    /// <param name="scanSetAssemblies">閉世界として走査する assembly 名</param>
    /// <param name="additionalWalkedNamespaces">標準の純粋 namespace に加えて走査する namespace</param>
    public MetadataCalleeScan(
        IEnumerable<string> artifactPaths,
        IEnumerable<string> scanSetAssemblies,
        IEnumerable<string>? additionalWalkedNamespaces = null)
    {
        ArgumentNullException.ThrowIfNull(artifactPaths);
        ArgumentNullException.ThrowIfNull(scanSetAssemblies);

        ArtifactPaths = new ReadOnlyCollection<string>(artifactPaths.ToArray());
        ScanSetAssemblies = scanSetAssemblies.ToFrozenSet(StringComparer.Ordinal);
        AdditionalWalkedNamespaces = (additionalWalkedNamespaces ?? [])
            .ToFrozenSet(StringComparer.Ordinal);
    }

    /// <summary>安定した指定順の出荷 assembly パス</summary>
    /// <value>呼び出し側の列挙から複製したファイルパス</value>
    public IReadOnlyList<string> ArtifactPaths { get; }

    /// <summary>閉世界として走査する assembly 名</summary>
    /// <value>序数比較する assembly 名の集合</value>
    public IReadOnlySet<string> ScanSetAssemblies { get; }

    /// <summary>追加で走査する namespace</summary>
    /// <value>完全一致または子 namespace に適用する接頭辞の集合</value>
    public IReadOnlySet<string> AdditionalWalkedNamespaces { get; }
}
