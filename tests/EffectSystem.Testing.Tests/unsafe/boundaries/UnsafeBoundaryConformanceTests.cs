using EffectSystem.Testing.Tests.Scanning;
using EffectSystem.Testing.Unsafe;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Unsafe.Boundaries;

/// <summary>unsafe 境界終端規則の適合判定</summary>
public sealed class UnsafeTerminationConformanceTests
{
    /// <summary>escaped nameof 内の native method group 発火</summary>
    [Test]
    public async Task Escaped_nameof_does_not_hide_native_method_groups()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.EscapedNameOf,
            "EscapedNameof.cs"
        );

        var primitives = TerminationProbe
            .Primitives(UnsafeTerminationConformance.Violations(probe.Scan))
            .Order(StringComparer.Ordinal)
            .ToArray();

        await Assert
            .That(
                primitives.SequenceEqual([
                    "System.Runtime.InteropServices.DllImportAttribute use-site",
                    "System.Runtime.InteropServices.NativeLibrary",
                ])
            )
            .IsTrue();
    }

    /// <summary>Infrastructure unsafe primitive の非発火</summary>
    [Test]
    public async Task Infrastructure_unsafe_primitives_and_ordinary_managed_code_are_allowed()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.InfrastructureUnsafePrimitives,
            "InfrastructureUnsafePrimitives.cs"
        );

        var violations = UnsafeTerminationConformance.Violations(probe.Scan);

        await Assert.That(violations).IsEmpty();
    }
}
