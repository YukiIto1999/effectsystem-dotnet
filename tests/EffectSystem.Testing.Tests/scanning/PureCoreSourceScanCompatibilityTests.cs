using EffectSystem.Testing.Delegates;
using EffectSystem.Testing.Policies;
using EffectSystem.Testing.Reflection;
using EffectSystem.Testing.Scanning;
using EffectSystem.Testing.Tests.Delegates;
using EffectSystem.Testing.Unsafe;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Scanning;

/// <summary>source 走査指定の公開 API 互換性</summary>
public sealed class PureCoreSourceScanCompatibilityTests
{
    /// <summary>旧 scan を delegate、reflection、unsafe の既存適合判定で利用できること</summary>
    [Test]
    public async Task Legacy_constructor_remains_usable_by_existing_conformance()
    {
        using var delegateProbe = new DelegateLedgerProbe(
            DelegateLedgerProbeSources.Empty);
        using var terminationProbe = new TerminationProbe(
            "namespace Probe.Domain { internal sealed class Value; }",
            "Value.cs");

        var delegateViolations = DelegateLedgerConformance.DeclarationViolations(
            delegateProbe.Scan,
            []);
        var reflectionViolations = ReflectionTerminationConformance.Violations(
            terminationProbe.Scan);
        var unsafeViolations = UnsafeTerminationConformance.Violations(
            terminationProbe.Scan);

        await Assert.That(delegateViolations).IsEmpty();
        await Assert.That(reflectionViolations).IsEmpty();
        await Assert.That(unsafeViolations).IsEmpty();
        await Assert.That(delegateProbe.Scan.AssemblyName)
            .IsEqualTo("EffectSystem.Testing.PureCoreSourceScan");
    }

    /// <summary>旧 scan の仮 assembly 名を純粋方針 identity として受理しないこと</summary>
    [Test]
    public async Task Pure_policy_conformance_requires_explicit_assembly_identity()
    {
        using var probe = new DelegateLedgerProbe(
            DelegateLedgerProbeSources.Empty);
        var emptyLedger = new Dictionary<string, string>(StringComparer.Ordinal);

        var declarationViolations = PurePolicyConformance.DeclarationViolations(
            probe.Scan,
            emptyLedger);
        var useSiteViolations = PurePolicyConformance.UseSiteViolations(
            probe.Scan,
            emptyLedger);

        await Assert.That(declarationViolations.Count).IsEqualTo(1);
        await Assert.That(useSiteViolations.Count).IsEqualTo(1);
        await Assert.That(declarationViolations[0].Contains(
            "assembly identity",
            StringComparison.Ordinal)).IsTrue();
        await Assert.That(useSiteViolations[0].Contains(
            "assembly identity",
            StringComparison.Ordinal)).IsTrue();
    }
}
