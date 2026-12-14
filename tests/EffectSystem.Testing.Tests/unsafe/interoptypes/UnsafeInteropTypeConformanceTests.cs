using EffectSystem.Testing.Tests.Scanning;
using EffectSystem.Testing.Unsafe;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Unsafe.InteropTypes;

/// <summary>interop 型終端規則の適合判定</summary>
public sealed class UnsafeTerminationConformanceTests
{
    /// <summary>未列挙 interop API の発火</summary>
    [Test]
    public async Task Interop_namespace_and_runtime_helpers_type_rules_reject_unlisted_apis()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.PreviouslyUnlistedInteropApis,
            "PreviouslyUnlistedNativeApis.cs"
        );

        var primitives = TerminationProbe
            .Primitives(UnsafeTerminationConformance.Violations(probe.Scan))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        foreach (
            var expected in new[]
            {
                "System.Runtime.CompilerServices.RuntimeHelpers",
                "System.Runtime.InteropServices.GCHandle",
                "System.Runtime.InteropServices.MemoryMarshal",
                "System.Runtime.InteropServices.SafeHandle",
                "System.Runtime.InteropServices.StructLayoutAttribute",
                "System.RuntimeArgumentHandle",
            }
        )
        {
            await Assert.That(primitives.Contains(expected, StringComparer.Ordinal)).IsTrue();
        }
    }

    /// <summary>adapter 由来 interop 型の use-site 発火</summary>
    [Test]
    public async Task Interop_types_returned_by_adapters_are_rejected_at_pure_use_sites()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.InteropTypeUseSites,
            "InteropTypeUseSites.cs"
        );

        var violations = TerminationProbe
            .Primitives(UnsafeTerminationConformance.Violations(probe.Scan))
            .Where(primitive => primitive == "System.Runtime.InteropServices.GCHandle")
            .ToArray();

        await Assert.That(violations.Length).IsEqualTo(2);
    }

    /// <summary>wrapped interop 型の use-site 発火</summary>
    [Test]
    public async Task Wrapped_interop_types_are_rejected_at_pure_use_sites()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.WrappedInteropTypeUseSites,
            "WrappedInteropTypeUseSites.cs"
        );

        var violations = TerminationProbe.Primitives(
            UnsafeTerminationConformance.Violations(probe.Scan)
        );
        var interopViolations = violations
            .Where(primitive => primitive == "System.Runtime.InteropServices.GCHandle")
            .ToArray();

        await Assert.That(interopViolations.Length).IsEqualTo(4);
        await Assert
            .That(
                violations.Contains(
                    "System.Runtime.InteropServices.SafeHandle",
                    StringComparer.Ordinal
                )
            )
            .IsTrue();
        await Assert
            .That(
                violations.Contains(
                    "System.Runtime.InteropServices.ICustomMarshaler",
                    StringComparer.Ordinal
                )
            )
            .IsTrue();
    }

    /// <summary>SafeHandle 派生型の use-site 発火</summary>
    [Test]
    public async Task Safe_handle_derived_types_are_rejected_at_pure_use_sites()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.SafeHandleDerivedUseSite,
            "SafeHandleDerivedUseSite.cs"
        );

        var violations = TerminationProbe
            .Primitives(UnsafeTerminationConformance.Violations(probe.Scan))
            .Where(primitive => primitive == "System.Runtime.InteropServices.SafeHandle")
            .ToArray();

        await Assert.That(violations.Length).IsEqualTo(1);
    }
}
