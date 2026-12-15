using EffectSystem.Domain;
using EffectSystem.Testing.Scanning;

namespace EffectSystem.Testing.Tests.Delegates;

/// <summary>実ファイルを走査する delegate 台帳 probe</summary>
internal sealed class DelegateLedgerProbe : IDisposable
{
    /// <summary>probe 用一時 repository の root path</summary>
    private readonly string repoRoot;

    /// <summary>delegate 台帳 probe の構築</summary>
    /// <param name="source">走査対象の C# source</param>
    /// <param name="additionalPureNamespaces">追加する純粋 namespace</param>
    /// <param name="relativeSourcePath">一時 repository 内の source 相対 path</param>
    internal DelegateLedgerProbe(
        string source,
        IEnumerable<string>? additionalPureNamespaces = null,
        string relativeSourcePath = "probe/DelegateSeam.cs"
    )
    {
        repoRoot = Path.Combine(
            Path.GetTempPath(),
            $"EffectSystem.Testing.DelegateLedgerProbe.{Guid.NewGuid():N}"
        );
        var sourcePath = Path.Combine(repoRoot, relativeSourcePath);
        var sourceRoot =
            Path.GetDirectoryName(sourcePath)
            ?? throw new InvalidOperationException("probe source directory が見つからない");
        Directory.CreateDirectory(sourceRoot);
        File.WriteAllText(sourcePath, source);

        Scan = new PureCoreSourceScan(
            repoRoot,
            [sourceRoot],
            ["bin", "obj"],
            [typeof(Effect<,,>).Assembly.Location],
            additionalPureNamespaces
        );
    }

    /// <summary>probe に対応する source 走査指定</summary>
    internal PureCoreSourceScan Scan { get; }

    /// <summary>probe 用一時 repository の破棄</summary>
    public void Dispose() => Directory.Delete(repoRoot, recursive: true);
}
