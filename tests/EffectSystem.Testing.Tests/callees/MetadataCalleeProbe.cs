using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using EffectSystem.Testing.Callees;
using EffectSystem.Testing.Scanning;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace EffectSystem.Testing.Tests.Callees;

/// <summary>Roslyn で生成した出荷 IL 相当の probe</summary>
internal static class MetadataCalleeProbe
{
    internal static IReadOnlyList<string> Violations(
        string source,
        MetadataCalleeLedger? ledger = null,
        IEnumerable<string>? additionalWalkedNamespaces = null,
        IEnumerable<string>? scanSetAssemblies = null
    )
    {
        using var stream = Emit(source);
        using var peReader = new PEReader(stream, PEStreamOptions.LeaveOpen);
        var scan = new MetadataCalleeScan(
            [],
            scanSetAssemblies ?? ["Probe"],
            additionalWalkedNamespaces
        );
        return MetadataCalleeConformance.Violations(
            peReader,
            scan,
            ledger ?? MetadataCalleeLedger.CompilerScaffolding
        );
    }

    internal static IReadOnlyList<string> ViolationsFromArtifactPath(
        string source,
        MetadataCalleeLedger? ledger = null
    )
    {
        using var stream = Emit(source);
        var artifactPath = Path.Combine(
            Path.GetTempPath(),
            $"EffectSystem.Testing.Probe.{Guid.NewGuid():N}.dll"
        );
        try
        {
            File.WriteAllBytes(artifactPath, stream.ToArray());
            var scan = new MetadataCalleeScan([artifactPath], ["Probe"]);
            return MetadataCalleeConformance.Violations(
                scan,
                ledger ?? MetadataCalleeLedger.CompilerScaffolding
            );
        }
        finally
        {
            File.Delete(artifactPath);
        }
    }

    internal static bool ContainsType(IEnumerable<string> violations, string canonicalType) =>
        violations.Any(violation =>
            violation.StartsWith(canonicalType + " [", StringComparison.Ordinal)
        );

    internal static bool ContainsMember(
        IEnumerable<string> violations,
        string canonicalType,
        string member
    ) =>
        violations.Any(violation =>
            violation.StartsWith(canonicalType + " [", StringComparison.Ordinal)
            && violation.EndsWith(": " + member, StringComparison.Ordinal)
        );

    private static MemoryStream Emit(string source)
    {
        var compilation = CSharpCompilation.Create(
            "Probe",
            [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview))],
            References(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );

        var stream = new MemoryStream();
        var emitResult = compilation.Emit(stream);
        if (!emitResult.Success)
        {
            stream.Dispose();
            throw new InvalidOperationException(
                "probe source の Emit に失敗した:\n  "
                    + string.Join(
                        "\n  ",
                        emitResult
                            .Diagnostics.Where(diagnostic =>
                                diagnostic.Severity == DiagnosticSeverity.Error
                            )
                            .Select(diagnostic => diagnostic.ToString())
                    )
            );
        }

        stream.Position = 0;
        return stream;
    }

    private static MetadataReference[] References() =>
        ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.Ordinal)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToArray();
}
