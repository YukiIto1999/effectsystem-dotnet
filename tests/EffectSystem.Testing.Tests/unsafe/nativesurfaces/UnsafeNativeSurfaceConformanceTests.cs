using EffectSystem.Testing.Tests.Scanning;
using EffectSystem.Testing.Unsafe;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Unsafe.NativeSurfaces;

/// <summary>ネイティブ API 終端規則の適合判定</summary>
public sealed class UnsafeTerminationConformanceTests
{
    /// <summary>NativeLibrary surface の発火</summary>
    [Test]
    public async Task Native_library_invocations_and_method_groups_are_rejected()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.NativeLibrarySurface,
            "NativeLibrarySurface.cs"
        );

        var primitives = TerminationProbe
            .Primitives(UnsafeTerminationConformance.Violations(probe.Scan))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        await Assert
            .That(
                primitives.Contains(
                    "System.Runtime.InteropServices.NativeLibrary",
                    StringComparer.Ordinal
                )
            )
            .IsTrue();
    }

    /// <summary>NativeMemory surface の発火</summary>
    [Test]
    public async Task Native_memory_invocations_and_method_groups_are_rejected()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.NativeMemorySurface,
            "NativeMemorySurface.cs"
        );

        var primitives = TerminationProbe
            .Primitives(UnsafeTerminationConformance.Violations(probe.Scan))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        await Assert
            .That(
                primitives.Contains(
                    "System.Runtime.InteropServices.NativeMemory",
                    StringComparer.Ordinal
                )
            )
            .IsTrue();
    }

    /// <summary>AssemblyLoadContext unmanaged load の全発火</summary>
    [Test]
    public async Task Assembly_load_context_unmanaged_load_is_rejected()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.AssemblyLoadContextUnmanagedLoad,
            "AssemblyLoadContextUnmanagedLoad.cs"
        );

        var primitives = TerminationProbe
            .Primitives(UnsafeTerminationConformance.Violations(probe.Scan))
            .Order(StringComparer.Ordinal)
            .ToArray();

        await Assert
            .That(
                primitives.SequenceEqual([
                    "System.Runtime.Loader.AssemblyLoadContext.LoadUnmanagedDll",
                    "System.Runtime.Loader.AssemblyLoadContext.LoadUnmanagedDll",
                    "System.Runtime.Loader.AssemblyLoadContext.LoadUnmanagedDllFromPath",
                    "System.Runtime.Loader.AssemblyLoadContext.LoadUnmanagedDllFromPath",
                ])
            )
            .IsTrue();
    }
}
