using System.Collections.Frozen;
using System.Collections.ObjectModel;

namespace EffectSystem.Testing.Callees;

/// <summary>コンパイル済みアセンブリから呼び出し先を検査する範囲の指定</summary>
public sealed record MetadataCalleeScan
{
    /// <summary>検査する PE ファイルと、その中でメソッド本体を読む名前空間の指定</summary>
    /// <param name="artifactPaths">メソッド本体を検査する DLL または実行ファイルのパス</param>
    /// <param name="scanSetAssemblies">検査対象に含めるアセンブリの単純名。各 PE ファイルの宣言名もこの集合に含めること</param>
    /// <param name="additionalWalkedNamespaces">Domain、Application に加えてメソッド本体を検査する名前空間。子名前空間も対象</param>
    public MetadataCalleeScan(
        IEnumerable<string> artifactPaths,
        IEnumerable<string> scanSetAssemblies,
        IEnumerable<string>? additionalWalkedNamespaces = null
    )
    {
        ArgumentNullException.ThrowIfNull(artifactPaths);
        ArgumentNullException.ThrowIfNull(scanSetAssemblies);

        ArtifactPaths = new ReadOnlyCollection<string>(artifactPaths.ToArray());
        ScanSetAssemblies = scanSetAssemblies.ToFrozenSet(StringComparer.Ordinal);
        AdditionalWalkedNamespaces = (additionalWalkedNamespaces ?? []).ToFrozenSet(
            StringComparer.Ordinal
        );
    }

    /// <summary>検査する PE ファイルのパス</summary>
    /// <value>指定順を保った読み取り専用の一覧</value>
    public IReadOnlyList<string> ArtifactPaths { get; }

    /// <summary>検査対象に含めるアセンブリの単純名</summary>
    /// <value>序数比較する読み取り専用の集合</value>
    public IReadOnlySet<string> ScanSetAssemblies { get; }

    /// <summary>Domain、Application に加えてメソッド本体を検査する名前空間</summary>
    /// <value>完全一致した名前空間とその子名前空間に適用する接頭辞の集合</value>
    public IReadOnlySet<string> AdditionalWalkedNamespaces { get; }
}
