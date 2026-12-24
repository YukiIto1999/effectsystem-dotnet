using System.Collections.Frozen;
using System.Collections.ObjectModel;

namespace EffectSystem.Testing.Scanning;

/// <summary>ソースコード検査で使うファイル範囲、アセンブリ名、参照アセンブリ、対象名前空間の指定</summary>
/// <remarks>
/// ソースルート以下の <c>*.cs</c> を再帰的に読み、除外するパス要素を含むファイルは対象外。
/// 参照アセンブリはシンボル解決にだけ使い、そのメソッド本体は検査しない。
/// TypeModeling の generator が作る宣言もシンボル解決にだけ使い、生成コードは検査しない。
/// </remarks>
public sealed record PureCoreSourceScan
{
    private const string LegacyAssemblyName = "EffectSystem.Testing.PureCoreSourceScan";

    /// <summary>Microsoft.NET.Sdk が生成する implicit usings 既定</summary>
    private const string SdkImplicitUsings = """
        global using System;
        global using System.Collections.Generic;
        global using System.IO;
        global using System.Linq;
        global using System.Net.Http;
        global using System.Threading;
        global using System.Threading.Tasks;
        """;

    /// <summary>アセンブリ名を指定せずにソースコードの検査範囲を構築</summary>
    /// <remarks>宣言キーに実際のアセンブリ名が必要なポリシー検査では使用できない</remarks>
    /// <param name="repoRoot">相対パスの基準と、違反表示の基準にするリポジトリのルートディレクトリ</param>
    /// <param name="sourceRoots">C# ファイルを再帰的に検索するディレクトリ。相対パスは <paramref name="repoRoot"/> を基準に解決</param>
    /// <param name="excludedPathSegments">一致するパス要素を 1 つでも含むファイルを検査から除外する名前</param>
    /// <param name="referenceAssemblyPaths">Roslyn のシンボル解決へ追加するアセンブリファイル</param>
    /// <param name="additionalPureNamespaces">Domain、Application に加えて検査する名前空間。子名前空間も対象</param>
    /// <param name="globalUsings">検査用コンパイルへ追加する global using。既定値は Microsoft.NET.Sdk の暗黙の using</param>
    public PureCoreSourceScan(
        string repoRoot,
        IEnumerable<string> sourceRoots,
        IEnumerable<string> excludedPathSegments,
        IEnumerable<string> referenceAssemblyPaths,
        IEnumerable<string>? additionalPureNamespaces = null,
        string globalUsings = SdkImplicitUsings
    )
        : this(
            repoRoot,
            LegacyAssemblyName,
            sourceRoots,
            excludedPathSegments,
            referenceAssemblyPaths,
            additionalPureNamespaces,
            globalUsings,
            hasExplicitAssemblyIdentity: false
        ) { }

    /// <summary>アセンブリ名を含むソースコードの検査範囲を構築</summary>
    /// <param name="repoRoot">相対パスの基準と、違反表示の基準にするリポジトリのルートディレクトリ</param>
    /// <param name="assemblyName">宣言キーと検査用コンパイルに使うアセンブリの単純名</param>
    /// <param name="sourceRoots">C# ファイルを再帰的に検索するディレクトリ。相対パスは <paramref name="repoRoot"/> を基準に解決</param>
    /// <param name="excludedPathSegments">一致するパス要素を 1 つでも含むファイルを検査から除外する名前</param>
    /// <param name="referenceAssemblyPaths">Roslyn のシンボル解決へ追加するアセンブリファイル</param>
    /// <param name="additionalPureNamespaces">Domain、Application に加えて検査する名前空間。子名前空間も対象</param>
    /// <param name="globalUsings">検査用コンパイルへ追加する global using。既定値は Microsoft.NET.Sdk の暗黙の using</param>
    public PureCoreSourceScan(
        string repoRoot,
        string assemblyName,
        IEnumerable<string> sourceRoots,
        IEnumerable<string> excludedPathSegments,
        IEnumerable<string> referenceAssemblyPaths,
        IEnumerable<string>? additionalPureNamespaces = null,
        string globalUsings = SdkImplicitUsings
    )
        : this(
            repoRoot,
            assemblyName,
            sourceRoots,
            excludedPathSegments,
            referenceAssemblyPaths,
            additionalPureNamespaces,
            globalUsings,
            hasExplicitAssemblyIdentity: true
        ) { }

    private PureCoreSourceScan(
        string repoRoot,
        string assemblyName,
        IEnumerable<string> sourceRoots,
        IEnumerable<string> excludedPathSegments,
        IEnumerable<string> referenceAssemblyPaths,
        IEnumerable<string>? additionalPureNamespaces,
        string globalUsings,
        bool hasExplicitAssemblyIdentity
    )
    {
        ArgumentNullException.ThrowIfNull(repoRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(assemblyName);
        ArgumentNullException.ThrowIfNull(sourceRoots);
        ArgumentNullException.ThrowIfNull(excludedPathSegments);
        ArgumentNullException.ThrowIfNull(referenceAssemblyPaths);
        ArgumentNullException.ThrowIfNull(globalUsings);

        RepoRoot = repoRoot;
        AssemblyName = assemblyName;
        HasExplicitAssemblyIdentity = hasExplicitAssemblyIdentity;
        SourceRoots = new ReadOnlyCollection<string>(sourceRoots.ToArray());
        ExcludedPathSegments = excludedPathSegments.ToFrozenSet(StringComparer.Ordinal);
        ReferenceAssemblyPaths = new ReadOnlyCollection<string>(referenceAssemblyPaths.ToArray());
        AdditionalPureNamespaces = (additionalPureNamespaces ?? []).ToFrozenSet(
            StringComparer.Ordinal
        );
        GlobalUsings = globalUsings;
    }

    /// <summary>相対パスの解決と違反表示に使うルートディレクトリ</summary>
    /// <value>コンストラクターに渡されたパス</value>
    public string RepoRoot { get; }

    /// <summary>検査対象プロジェクトのアセンブリ単純名</summary>
    /// <value>Roslyn コンパイルと宣言キーに使う名前</value>
    public string AssemblyName { get; }

    /// <summary>呼び出し側が実 assembly identity を明示したか</summary>
    internal bool HasExplicitAssemblyIdentity { get; }

    /// <summary>C# ファイルを再帰的に検索するディレクトリ</summary>
    /// <value>指定順を保った読み取り専用の一覧</value>
    public IReadOnlyList<string> SourceRoots { get; }

    /// <summary>検査から除外するパス要素の名前</summary>
    /// <value>序数比較する読み取り専用の集合</value>
    public IReadOnlySet<string> ExcludedPathSegments { get; }

    /// <summary>Roslyn のシンボル解決へ追加するアセンブリファイル</summary>
    /// <value>指定順を保った読み取り専用の一覧</value>
    public IReadOnlyList<string> ReferenceAssemblyPaths { get; }

    /// <summary>Domain、Application に加えて検査する名前空間</summary>
    /// <value>完全一致した名前空間とその子名前空間に適用する接頭辞の集合</value>
    public IReadOnlySet<string> AdditionalPureNamespaces { get; }

    /// <summary>検査用コンパイルへ追加する global using</summary>
    /// <value>1 つの追加構文木として解析する C# コード</value>
    public string GlobalUsings { get; }
}
