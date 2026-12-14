using EffectSystem.Testing.Delegates;
using EffectSystem.Testing.Scanning;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Delegates;

/// <summary>delegate 台帳 key の compilation identity 境界</summary>
public sealed class DelegateLedgerIdentityConformanceTests
{
    /// <summary>source path 移動に対する宣言 key の不変性</summary>
    [Test]
    public async Task Declaration_keys_are_stable_when_only_the_source_path_changes()
    {
        const string sdkImplicitUsings = """
            global using System;
            global using System.Collections.Generic;
            global using System.IO;
            global using System.Linq;
            global using System.Net.Http;
            global using System.Threading;
            global using System.Threading.Tasks;
            """;
        using var original = new DelegateLedgerProbe(
            DelegateLedgerProbeSources.DeclarationSeams,
            relativeSourcePath: "original/DelegateSeam.cs"
        );
        using var moved = new DelegateLedgerProbe(
            DelegateLedgerProbeSources.DeclarationSeams,
            relativeSourcePath: "moved/RenamedSeam.cs"
        );

        var originalDeclarations = DelegateDeclarationScanner.Scan(
            PureCoreSourceCompilation.Create(original.Scan),
            original.Scan
        );
        var movedDeclarations = DelegateDeclarationScanner.Scan(
            PureCoreSourceCompilation.Create(moved.Scan),
            moved.Scan
        );
        var originalKeys = originalDeclarations.Select(declaration => declaration.Key).ToArray();
        var movedKeys = movedDeclarations.Select(declaration => declaration.Key).ToArray();
        var explicitGlobalUsings = new PureCoreSourceScan(
            original.Scan.RepoRoot,
            original.Scan.AssemblyName,
            original.Scan.SourceRoots,
            original.Scan.ExcludedPathSegments,
            original.Scan.ReferenceAssemblyPaths,
            original.Scan.AdditionalPureNamespaces,
            globalUsings: string.Empty
        );

        await Assert.That(originalKeys.SequenceEqual(movedKeys)).IsTrue();
        await Assert.That(original.Scan.GlobalUsings).IsEqualTo(sdkImplicitUsings);
        await Assert.That(explicitGlobalUsings.GlobalUsings).IsEmpty();
        await Assert
            .That(
                originalDeclarations.All(declaration =>
                    declaration.Display.Contains(
                        " <- original/DelegateSeam.cs:",
                        StringComparison.Ordinal
                    )
                )
            )
            .IsTrue();
        await Assert
            .That(
                movedDeclarations.All(declaration =>
                    declaration.Display.Contains(
                        " <- moved/RenamedSeam.cs:",
                        StringComparison.Ordinal
                    )
                )
            )
            .IsTrue();
    }
}
