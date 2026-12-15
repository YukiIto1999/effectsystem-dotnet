using EffectSystem.Testing.Tests.Scanning;
using EffectSystem.Testing.Unsafe;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Unsafe.PointerPrimitives;

/// <summary>unsafe ポインター終端規則の適合判定</summary>
public sealed class UnsafeTerminationConformanceTests
{
    /// <summary>raw data pointer primitive の全発火</summary>
    [Test]
    public async Task Raw_data_pointer_primitives_are_rejected()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.RawDataPointers,
            "RawDataPointers.cs"
        );

        var primitives = TerminationProbe
            .Primitives(UnsafeTerminationConformance.Violations(probe.Scan))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

        await Assert
            .That(
                primitives.SequenceEqual([
                    "address-of",
                    "pointer",
                    "pointer-indirection",
                    "pointer-member-access",
                    "unsafe",
                ])
            )
            .IsTrue();
    }

    /// <summary>stackalloc の raw pointer 弁別</summary>
    [Test]
    public async Task Raw_pointer_stackalloc_is_rejected_while_span_stackalloc_is_allowed()
    {
        using var rawProbe = new TerminationProbe(
            UnsafeTerminationProbeSources.RawPointerStackalloc,
            "RawPointerStackalloc.cs"
        );
        using var spanProbe = new TerminationProbe(
            UnsafeTerminationProbeSources.SpanStackalloc,
            "SpanStackalloc.cs"
        );

        var rawPrimitives = TerminationProbe
            .Primitives(UnsafeTerminationConformance.Violations(rawProbe.Scan))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var spanViolations = UnsafeTerminationConformance.Violations(spanProbe.Scan);

        await Assert.That(rawPrimitives.Contains("pointer", StringComparer.Ordinal)).IsTrue();
        await Assert.That(spanViolations).IsEmpty();
    }

    /// <summary>function pointer alias の発火</summary>
    [Test]
    public async Task Function_pointer_aliases_are_rejected()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.FunctionPointerAlias,
            "FunctionPointerAlias.cs"
        );

        var primitives = TerminationProbe
            .Primitives(UnsafeTerminationConformance.Violations(probe.Scan))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

        await Assert.That(primitives.SequenceEqual(["delegate*", "unsafe"])).IsTrue();
    }
}
