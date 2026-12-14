using EffectSystem.Testing.Tests.Scanning;
using EffectSystem.Testing.Unsafe;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Unsafe.CorePrimitives;

/// <summary>unsafe 基本終端規則の適合判定</summary>
public sealed class UnsafeTerminationConformanceTests
{
    /// <summary>unsafe context の全発火</summary>
    [Test]
    public async Task Unsafe_blocks_and_modifiers_are_rejected()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.UnsafeContexts,
            "UnsafeContexts.cs"
        );

        var primitives = TerminationProbe.Primitives(
            UnsafeTerminationConformance.Violations(probe.Scan)
        );

        await Assert.That(primitives.Count).IsEqualTo(2);
        await Assert.That(primitives.All(primitive => primitive == "unsafe")).IsTrue();
    }

    /// <summary>unsafe 基本終端の全発火</summary>
    [Test]
    public async Task Unsafe_as_dllimport_and_function_pointers_are_rejected()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.UnsafeAsDllImportFunctionPointers,
            "UnsafePrimitives.cs"
        );

        var primitives = TerminationProbe
            .Primitives(UnsafeTerminationConformance.Violations(probe.Scan))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

        await Assert
            .That(
                primitives.SequenceEqual([
                    "System.Runtime.CompilerServices.Unsafe",
                    "System.Runtime.InteropServices.DllImportAttribute",
                    "calli",
                    "delegate*",
                    "extern",
                    "unsafe",
                ])
            )
            .IsTrue();
    }

    /// <summary>native 低水準終端の全発火</summary>
    [Test]
    public async Task Typed_reference_library_import_calli_and_marshal_are_rejected()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.TypedReferenceLibraryImportCalliMarshal,
            "NativePrimitives.cs"
        );

        var primitives = TerminationProbe
            .Primitives(UnsafeTerminationConformance.Violations(probe.Scan))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

        await Assert
            .That(
                primitives.SequenceEqual([
                    "System.ArgIterator",
                    "System.Reflection.Emit.ILGenerator.EmitCalli",
                    "System.Reflection.Emit.OpCodes.Calli",
                    "System.Runtime.InteropServices.CallingConvention",
                    "System.Runtime.InteropServices.LibraryImportAttribute",
                    "System.Runtime.InteropServices.Marshal",
                    "System.RuntimeArgumentHandle",
                    "System.TypedReference",
                    "__arglist",
                    "__makeref",
                    "__refvalue",
                ])
            )
            .IsTrue();
    }
}
