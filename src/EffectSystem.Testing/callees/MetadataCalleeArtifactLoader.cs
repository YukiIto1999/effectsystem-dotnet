using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace EffectSystem.Testing.Callees;

/// <summary>metadata callee artifact 集合の loader</summary>
internal static class MetadataCalleeArtifactLoader
{
    /// <summary>artifact 集合の open</summary>
    /// <param name="scan">artifact 走査指定</param>
    /// <param name="artifacts">open 済み artifact の追加先</param>
    /// <returns>artifact 集合の違反</returns>
    internal static List<string> Open(
        MetadataCalleeScan scan,
        List<(string Path, FileStream Stream, PEReader Reader, string Assembly)> artifacts
    )
    {
        var violations = new List<string>();
        if (scan.ArtifactPaths.Count == 0)
        {
            violations.Add(
                MetadataCallee.Failure("!!scan::<artifacts>", "artifact path が空").Display
            );
            return violations;
        }

        foreach (var artifactPath in scan.ArtifactPaths)
            OpenArtifact(artifactPath, artifacts, violations);

        AddAssemblyMismatches(scan, artifacts, violations);
        return violations;
    }

    /// <summary>1 つの artifact の open</summary>
    /// <param name="artifactPath">artifact の path</param>
    /// <param name="artifacts">open 済み artifact の追加先</param>
    /// <param name="violations">読み取れない artifact の違反の追加先</param>
    private static void OpenArtifact(
        string artifactPath,
        List<(string Path, FileStream Stream, PEReader Reader, string Assembly)> artifacts,
        List<string> violations
    )
    {
        FileStream? stream = null;
        PEReader? peReader = null;
        try
        {
            stream = File.OpenRead(artifactPath);
            peReader = new PEReader(
                stream,
                PEStreamOptions.PrefetchEntireImage | PEStreamOptions.LeaveOpen
            );
            var reader = peReader.GetMetadataReader();
            var assembly = reader.GetString(reader.GetAssemblyDefinition().Name);
            artifacts.Add((artifactPath, stream, peReader, assembly));
        }
        catch (Exception exception)
        {
            peReader?.Dispose();
            stream?.Dispose();
            violations.Add(
                MetadataCallee
                    .Failure(
                        $"{artifactPath}::<artifact>",
                        $"artifact 読み取り不能 ({exception.GetType().Name})"
                    )
                    .Display
            );
        }
    }

    /// <summary>scan set と artifact の assembly の食い違いの検査</summary>
    /// <param name="scan">artifact 走査指定</param>
    /// <param name="artifacts">open 済み artifact</param>
    /// <param name="violations">食い違いの違反の追加先</param>
    private static void AddAssemblyMismatches(
        MetadataCalleeScan scan,
        List<(string Path, FileStream Stream, PEReader Reader, string Assembly)> artifacts,
        List<string> violations
    )
    {
        var artifactAssemblies = artifacts
            .Select(artifact => artifact.Assembly)
            .ToHashSet(StringComparer.Ordinal);

        foreach (
            var missing in scan.ScanSetAssemblies.Except(artifactAssemblies, StringComparer.Ordinal)
        )
        {
            violations.Add(
                MetadataCallee
                    .Failure(
                        $"{missing}::<scan set>",
                        "scan set assembly に対応する artifact がない"
                    )
                    .Display
            );
        }

        foreach (
            var unexpected in artifactAssemblies.Except(
                scan.ScanSetAssemblies,
                StringComparer.Ordinal
            )
        )
        {
            violations.Add(
                MetadataCallee
                    .Failure($"{unexpected}::<artifact>", "artifact assembly が scan set にない")
                    .Display
            );
        }
    }
}
