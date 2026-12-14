using EffectSystem.Domain;
using EffectSystem.Testing.Scanning;

namespace EffectSystem.Testing.Tests.Policies;

/// <summary>実ファイルを走査する純粋方針 source probe</summary>
internal sealed class PurePolicySourceProbe : IDisposable
{
    private readonly string repoRoot;

    internal PurePolicySourceProbe(
        string assemblyName,
        string source,
        string relativeSourcePath = "PolicySeams.cs"
    )
    {
        repoRoot = Path.Combine(
            Path.GetTempPath(),
            $"EffectSystem.Testing.PurePolicySourceProbe.{Guid.NewGuid():N}"
        );
        var sourceRoot = Path.Combine(repoRoot, "probe");
        var sourcePath = Path.Combine(sourceRoot, relativeSourcePath);
        Directory.CreateDirectory(
            Path.GetDirectoryName(sourcePath)
                ?? throw new InvalidOperationException("probe source directory がない")
        );
        File.WriteAllText(sourcePath, source);
        Scan = new PureCoreSourceScan(
            repoRoot,
            assemblyName,
            [sourceRoot],
            ["bin", "obj"],
            [typeof(Effect<,,>).Assembly.Location]
        );
    }

    /// <summary>probe に対応する source 走査指定</summary>
    internal PureCoreSourceScan Scan { get; }

    public void Dispose() => Directory.Delete(repoRoot, recursive: true);
}
