using System.Collections.Frozen;
using System.Collections.ObjectModel;

namespace EffectSystem.Testing.Scanning;

/// <summary>純粋核の source 走査指定</summary>
public sealed record PureCoreSourceScan
{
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

    /// <summary>純粋核の source 走査指定の構築</summary>
    /// <param name="repoRoot">走査対象 repository の root directory</param>
    /// <param name="sourceRoots">C# source を再帰走査する directory</param>
    /// <param name="excludedPathSegments">走査から除外する path segment 名</param>
    /// <param name="referenceAssemblyPaths">semantic 解決へ追加する assembly path</param>
    /// <param name="additionalPureNamespaces">固定規則へ追加する純粋 namespace</param>
    /// <param name="globalUsings">未指定時に Microsoft.NET.Sdk 既定を使う global using 文</param>
    public PureCoreSourceScan(
        string repoRoot,
        IEnumerable<string> sourceRoots,
        IEnumerable<string> excludedPathSegments,
        IEnumerable<string> referenceAssemblyPaths,
        IEnumerable<string>? additionalPureNamespaces = null,
        string globalUsings = SdkImplicitUsings)
    {
        ArgumentNullException.ThrowIfNull(repoRoot);
        ArgumentNullException.ThrowIfNull(sourceRoots);
        ArgumentNullException.ThrowIfNull(excludedPathSegments);
        ArgumentNullException.ThrowIfNull(referenceAssemblyPaths);
        ArgumentNullException.ThrowIfNull(globalUsings);

        RepoRoot = repoRoot;
        SourceRoots = new ReadOnlyCollection<string>(sourceRoots.ToArray());
        ExcludedPathSegments = excludedPathSegments.ToFrozenSet(StringComparer.Ordinal);
        ReferenceAssemblyPaths = new ReadOnlyCollection<string>(referenceAssemblyPaths.ToArray());
        AdditionalPureNamespaces = (additionalPureNamespaces ?? [])
            .ToFrozenSet(StringComparer.Ordinal);
        GlobalUsings = globalUsings;
    }

    /// <summary>走査対象 repository の root directory</summary>
    /// <value>違反表示の相対 path 基準</value>
    public string RepoRoot { get; }

    /// <summary>C# source を再帰走査する directory</summary>
    /// <value>呼び出し側の指定順で複製した directory</value>
    public IReadOnlyList<string> SourceRoots { get; }

    /// <summary>走査から除外する path segment 名</summary>
    /// <value>序数比較する segment 名の集合</value>
    public IReadOnlySet<string> ExcludedPathSegments { get; }

    /// <summary>semantic 解決へ追加する assembly path</summary>
    /// <value>呼び出し側の指定順で複製した assembly path</value>
    public IReadOnlyList<string> ReferenceAssemblyPaths { get; }

    /// <summary>固定規則へ追加する純粋 namespace</summary>
    /// <value>完全一致または子 namespace に適用する接頭辞の集合</value>
    public IReadOnlySet<string> AdditionalPureNamespaces { get; }

    /// <summary>semantic 解決へ補う global using 文</summary>
    /// <value>scan が構文木へ追加する global using 文</value>
    public string GlobalUsings { get; }
}
