using EffectSystem.Testing.Callees;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Callees;

/// <summary>closed world と台帳判定の検証</summary>
public sealed class MetadataCalleeConformanceTests
{
    /// <summary>mixed type に対する member 単位 allow-list</summary>
    [Test]
    public async Task Mixed_types_allow_only_the_listed_member_names()
    {
        var ledger = MetadataCalleeLedger.CompilerScaffolding.Add(
            mixedTypes: ["System.Guid", "System.IO.Path"],
            mixedTypeMembers: ["System.Guid::Empty", "System.IO.Path::GetExtension"]
        );
        var violations = MetadataCalleeProbe.Violations(
            MetadataCalleeProbeSources.MixedTypeMembers,
            ledger
        );

        await Assert
            .That(MetadataCalleeProbe.ContainsMember(violations, "System.Guid", "CreateVersion7"))
            .IsTrue();
        await Assert
            .That(
                MetadataCalleeProbe.ContainsMember(
                    violations,
                    "System.IO.Path",
                    "GetRandomFileName"
                )
            )
            .IsTrue();
        await Assert
            .That(MetadataCalleeProbe.ContainsMember(violations, "System.IO.Path", "GetTempPath"))
            .IsTrue();
        await Assert
            .That(MetadataCalleeProbe.ContainsMember(violations, "System.Guid", "Empty"))
            .IsFalse();
        await Assert
            .That(MetadataCalleeProbe.ContainsMember(violations, "System.IO.Path", "GetExtension"))
            .IsFalse();
    }

    /// <summary>走査 assembly 内の非 walked 型に対する namespace 許可の無効化</summary>
    [Test]
    public async Task In_scan_non_walked_types_remain_rejected_even_when_the_ledger_lists_the_namespace()
    {
        var ledger = MetadataCalleeLedger.CompilerScaffolding.Add(
            namespaces: ["Probe.Infrastructure"]
        );
        var violations = MetadataCalleeProbe.Violations(
            MetadataCalleeProbeSources.WalkedRegionSkip,
            ledger
        );

        await Assert
            .That(MetadataCalleeProbe.ContainsType(violations, "Probe.Infrastructure.Adapter"))
            .IsTrue();
    }

    /// <summary>追加 walked namespace の走査領域への組込み</summary>
    [Test]
    public async Task Additional_walked_namespaces_change_both_targets_and_origins()
    {
        var withoutAdditional = MetadataCalleeProbe.Violations(
            MetadataCalleeProbeSources.AdditionalWalkedNamespace
        );
        var withAdditional = MetadataCalleeProbe.Violations(
            MetadataCalleeProbeSources.AdditionalWalkedNamespace,
            additionalWalkedNamespaces: ["Probe.Shared"]
        );

        await Assert
            .That(MetadataCalleeProbe.ContainsType(withoutAdditional, "Probe.Shared.Helper"))
            .IsTrue();
        await Assert
            .That(MetadataCalleeProbe.ContainsType(withoutAdditional, "System.Threading.Monitor"))
            .IsFalse();
        await Assert
            .That(MetadataCalleeProbe.ContainsType(withAdditional, "Probe.Shared.Helper"))
            .IsFalse();
        await Assert
            .That(MetadataCalleeProbe.ContainsType(withAdditional, "System.Threading.Monitor"))
            .IsTrue();
    }

    /// <summary>platform の member token opcode に対する walker 処理集合の完全性</summary>
    [Test]
    public async Task Walker_handled_set_covers_every_platform_member_token_opcode()
    {
        var violations = MetadataCalleeConformance.WalkerCompletenessViolations();

        await Assert.That(violations).IsEmpty();
    }

    /// <summary>scan set 外 artifact assembly の既定拒否</summary>
    [Test]
    public async Task Artifact_assembly_outside_the_scan_set_is_default_denied()
    {
        var violations = MetadataCalleeProbe.Violations(
            MetadataCalleeProbeSources.Lock,
            scanSetAssemblies: ["Other"]
        );

        await Assert
            .That(
                violations.Any(item =>
                    item.Contains("Probe", StringComparison.Ordinal)
                    && item.Contains("scan set", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }

    /// <summary>artifact path 走査における scan set 制約</summary>
    [Test]
    public async Task Artifact_paths_use_the_same_scan_set_guard_as_in_memory_probes()
    {
        var scan = new MetadataCalleeScan(
            [typeof(MetadataCalleeConformance).Assembly.Location],
            ["Other"]
        );
        var violations = MetadataCalleeConformance.Violations(
            scan,
            MetadataCalleeLedger.CompilerScaffolding
        );

        await Assert
            .That(
                violations.Any(item =>
                    item.Contains("EffectSystem.Testing", StringComparison.Ordinal)
                    && item.Contains("scan set", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }

    /// <summary>public API による発行済み IL artifact の走査</summary>
    [Test]
    public async Task Artifact_paths_walk_emitted_images_through_the_public_api()
    {
        var violations = MetadataCalleeProbe.ViolationsFromArtifactPath(
            MetadataCalleeProbeSources.Lock
        );

        await Assert
            .That(MetadataCalleeProbe.ContainsType(violations, "System.Threading.Monitor"))
            .IsTrue();
    }

    /// <summary>scan set assembly ごとの artifact 必須制約</summary>
    [Test]
    public async Task Every_scan_set_assembly_requires_a_corresponding_artifact()
    {
        var scan = new MetadataCalleeScan(
            [typeof(MetadataCalleeConformance).Assembly.Location],
            ["EffectSystem.Testing", "Missing.Assembly"]
        );
        var violations = MetadataCalleeConformance.Violations(
            scan,
            MetadataCalleeLedger.CompilerScaffolding
        );

        await Assert
            .That(
                violations.Any(item =>
                    item.Contains("Missing.Assembly", StringComparison.Ordinal)
                    && item.Contains("artifact", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }

    /// <summary>不整合 ledger に対する callee 判定前の拒否</summary>
    [Test]
    public async Task Inconsistent_ledgers_are_rejected_before_callee_allowance()
    {
        var ledger = new MetadataCalleeLedger(
            uniformTypes: ["System.Guid"],
            mixedTypes: ["System.Guid"],
            mixedTypeMembers: ["System.Guid::CreateVersion7"]
        );
        var violations = MetadataCalleeProbe.Violations(
            MetadataCalleeProbeSources.MixedTypeMembers,
            ledger
        );

        await Assert.That(violations).Contains("一様型と混在型の重複: System.Guid");
    }
}
