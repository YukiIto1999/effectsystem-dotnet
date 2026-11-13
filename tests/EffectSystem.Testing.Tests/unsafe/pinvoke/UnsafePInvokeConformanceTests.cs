using EffectSystem.Testing.Tests.Scanning;
using EffectSystem.Testing.Unsafe;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Unsafe.PInvoke;

/// <summary>PInvoke 終端規則の適合判定</summary>
public sealed class UnsafeTerminationConformanceTests
{
    /// <summary>adapter 宣言 PInvoke use-site の発火件数</summary>
    [Test]
    public async Task PInvoke_use_sites_declared_in_adapter_namespaces_are_rejected()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.PInvokeUseSites,
            "PInvokeUseSites.cs"
        );

        var primitiveCounts = TerminationProbe
            .Primitives(UnsafeTerminationConformance.Violations(probe.Scan))
            .GroupBy(primitive => primitive, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var expected = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["System.Runtime.InteropServices.DllImportAttribute use-site"] = 2,
            ["System.Runtime.InteropServices.LibraryImportAttribute use-site"] = 2,
            ["extern use-site"] = 2,
        };

        await Assert.That(primitiveCounts.Count).IsEqualTo(expected.Count);
        foreach (var (primitive, expectedCount) in expected)
            await Assert
                .That(primitiveCounts.GetValueOrDefault(primitive))
                .IsEqualTo(expectedCount);
    }

    /// <summary>PInvoke 暗黙呼び出しの発火件数</summary>
    [Test]
    public async Task PInvoke_operator_and_accessor_use_sites_are_rejected()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.PInvokeOperatorAccessorUseSites,
            "PInvokeOperatorAccessorUseSites.cs"
        );

        var primitiveCounts = TerminationProbe
            .Primitives(UnsafeTerminationConformance.Violations(probe.Scan))
            .GroupBy(primitive => primitive, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var expected = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["System.Runtime.InteropServices.DllImportAttribute use-site"] = 7,
            ["extern use-site"] = 1,
        };

        await Assert.That(primitiveCounts.Count).IsEqualTo(expected.Count);
        foreach (var (primitive, expectedCount) in expected)
            await Assert
                .That(primitiveCounts.GetValueOrDefault(primitive))
                .IsEqualTo(expectedCount);
    }

    /// <summary>条件付き代入の setter と通常の読取りの getter の区別</summary>
    [Test]
    public async Task Coalescing_assignment_checks_both_native_accessors_without_writing_on_read()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.CoalescingAccessorUseSites,
            "CoalescingAccessorUseSites.cs"
        );

        var primitiveCounts = TerminationProbe
            .Primitives(UnsafeTerminationConformance.Violations(probe.Scan))
            .GroupBy(primitive => primitive, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

        await Assert.That(primitiveCounts.Count).IsEqualTo(2);
        await Assert
            .That(
                primitiveCounts.GetValueOrDefault(
                    "System.Runtime.InteropServices.DllImportAttribute use-site"
                )
            )
            .IsEqualTo(2);
        await Assert.That(primitiveCounts.GetValueOrDefault("extern use-site")).IsEqualTo(1);
    }

    /// <summary>extern member 宣言の発火件数</summary>
    [Test]
    public async Task Extern_operators_properties_events_and_indexers_are_rejected()
    {
        using var probe = new TerminationProbe(
            UnsafeTerminationProbeSources.ExternMembers,
            "ExternMembers.cs"
        );

        var primitiveCounts = TerminationProbe
            .Primitives(UnsafeTerminationConformance.Violations(probe.Scan))
            .GroupBy(primitive => primitive, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

        await Assert.That(primitiveCounts.Count).IsEqualTo(2);
        await Assert.That(primitiveCounts.GetValueOrDefault("extern")).IsEqualTo(5);
        await Assert
            .That(
                primitiveCounts.GetValueOrDefault(
                    "System.Runtime.InteropServices.DllImportAttribute"
                )
            )
            .IsEqualTo(4);
    }
}
