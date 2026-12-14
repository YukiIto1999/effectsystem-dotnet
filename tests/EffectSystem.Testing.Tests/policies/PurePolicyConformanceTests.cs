using EffectSystem.Testing.Callees;
using EffectSystem.Testing.Policies;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Testing.Closure;

namespace EffectSystem.Testing.Tests.Policies;

/// <summary>純粋方針の契約閉包と台帳の適合判定</summary>
public sealed class PurePolicyConformanceTests
{
    /// <summary>継承と generic を含む全 implementer を solution 閉包で閉じること</summary>
    [Test]
    public async Task Contract_violations_accept_closed_friend_implementers_and_assembly_qualified_keys()
    {
        using var probe = PurePolicyClosureProbe.Create();

        var violations = PurePolicyConformance.ContractViolations(
            probe.Closure,
            PurePolicyClosureProbe.ContractLedger()
        );

        await Assert.That(violations).IsEmpty();
    }

    /// <summary>契約閉包と既存 metadata callee 検査の同じ設営義務での合成</summary>
    [Test]
    public async Task Contract_closure_composes_with_existing_metadata_callee_conformance()
    {
        using var probe = PurePolicyClosureProbe.Create();
        var contractViolations = PurePolicyConformance.ContractViolations(
            probe.Closure,
            PurePolicyClosureProbe.ContractLedger()
        );
        var metadataViolations = MetadataCalleeConformance.Violations(
            new MetadataCalleeScan(probe.ArtifactPaths, probe.AssemblyNames),
            MetadataCalleeLedger.CompilerScaffolding
        );

        await Assert.That(contractViolations.Concat(metadataViolations)).IsEmpty();
    }

    /// <summary>friend 宣言が指す閉包外 metadata assembly の拒否</summary>
    [Test]
    public async Task Contract_violations_reject_metadata_friends_outside_the_solution_closure()
    {
        using var probe = PurePolicyClosureProbe.Create(
            metadataFriend: true,
            includeMetadataTypes: true
        );

        var violations = PurePolicyConformance.ContractViolations(
            probe.Closure,
            PurePolicyClosureProbe.ContractLedger()
        );

        await Assert
            .That(
                violations.Any(violation =>
                    violation.Contains(
                        "Probe.Policy.MetadataImplementation",
                        StringComparison.Ordinal
                    ) && violation.Contains("閉包外", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }

    /// <summary>純粋 namespace 外にある abstract または具象 implementer の拒否</summary>
    [Test]
    public async Task Contract_violations_reject_implementers_outside_pure_namespaces()
    {
        using var probe = PurePolicyClosureProbe.Create(PurePolicyImplementationProbe.ImpureClass);

        var violations = PurePolicyConformance.ContractViolations(
            probe.Closure,
            PurePolicyClosureProbe.ContractLedger()
        );

        await Assert
            .That(
                violations.Any(violation =>
                    violation.Contains(
                        "Probe.Infrastructure.AbstractPolicy",
                        StringComparison.Ordinal
                    ) && violation.Contains("純粋 namespace 外", StringComparison.Ordinal)
                )
            )
            .IsTrue();
        await Assert
            .That(
                violations.Any(violation =>
                    violation.Contains(
                        "Probe.Infrastructure.GenericPolicy",
                        StringComparison.Ordinal
                    ) && violation.Contains("純粋 namespace 外", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }

    /// <summary>Application と Infrastructure の非方針派生 interface の拒否</summary>
    [Test]
    public async Task Contract_violations_reject_derived_interfaces_that_are_not_pure_contracts()
    {
        using var application = PurePolicyClosureProbe.Create(
            PurePolicyImplementationProbe.ApplicationDerivedInterface
        );
        using var infrastructure = PurePolicyClosureProbe.Create(
            PurePolicyImplementationProbe.InfrastructureDerivedInterface
        );

        var applicationViolations = PurePolicyConformance.ContractViolations(
            application.Closure,
            PurePolicyClosureProbe.ContractLedger()
        );
        var infrastructureViolations = PurePolicyConformance.ContractViolations(
            infrastructure.Closure,
            PurePolicyClosureProbe.ContractLedger()
        );

        await Assert
            .That(
                applicationViolations.Any(violation =>
                    violation.Contains("Probe.Application.IImpurePolicy", StringComparison.Ordinal)
                    && violation.Contains("純粋方針 contract でない", StringComparison.Ordinal)
                )
            )
            .IsTrue();
        await Assert
            .That(
                infrastructureViolations.Any(violation =>
                    violation.Contains(
                        "Probe.Infrastructure.IImpurePolicy",
                        StringComparison.Ordinal
                    ) && violation.Contains("純粋方針 contract でない", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }

    /// <summary>Domain 派生 contract が宣言する推移 friend も閉包へ含めること</summary>
    [Test]
    public async Task Contract_violations_follow_friends_of_derived_domain_contracts()
    {
        using var probe = PurePolicyClosureProbe.Create(
            PurePolicyImplementationProbe.DomainDerivedContractWithMetadataFriend
        );
        var ledger = PurePolicyClosureProbe
            .ContractLedger()
            .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
        ledger["Probe.Policy.Implementations::Probe.Domain.IDerivedPolicy"] =
            "別 assembly の Domain 派生方針";

        var violations = PurePolicyConformance.ContractViolations(probe.Closure, ledger);

        await Assert
            .That(
                violations.Any(violation =>
                    violation.Contains("Probe.Policy.TransitiveMetadata", StringComparison.Ordinal)
                    && violation.Contains("閉包外", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }

    /// <summary>空の review 根拠の拒否</summary>
    [Test]
    public async Task Contract_violations_reject_empty_justifications()
    {
        using var probe = PurePolicyClosureProbe.Create();
        var ledger = PurePolicyClosureProbe
            .ContractLedger()
            .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
        ledger["Probe.Policy.Contracts::Probe.Domain.IPolicy`1"] = " ";

        var violations = PurePolicyConformance.ContractViolations(probe.Closure, ledger);

        await Assert
            .That(
                violations.Any(violation =>
                    violation.Contains("根拠なし", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }

    /// <summary>構造または所有条件を満たさない型を方針として自己申告できないこと</summary>
    [Test]
    public async Task Contract_violations_reject_overbroad_self_declared_claims()
    {
        using var probe = PurePolicyClosureProbe.Create();
        var ledger = PurePolicyClosureProbe
            .ContractLedger()
            .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
        ledger["Probe.Policy.Contracts::Probe.Domain.IAttributedPort"] = "属性による自己申告";
        ledger["Probe.Policy.Contracts::Probe.Domain.IUnknown"] = "面のない自己申告";
        ledger["Probe.Policy.Contracts::Probe.Domain.IByRefPolicy"] = "ref 戻り値を含む自己申告";
        ledger["Probe.Policy.Contracts::Probe.Domain.IPublicPolicy"] = "public contract の自己申告";
        ledger["Probe.Policy.Contracts::Probe.Application.IApplicationPolicy"] =
            "Application 所有 contract の自己申告";

        var violations = PurePolicyConformance.ContractViolations(probe.Closure, ledger);

        await Assert
            .That(
                violations.Count(violation =>
                    violation.Contains("過剰台帳", StringComparison.Ordinal)
                )
            )
            .IsEqualTo(5);
    }

    /// <summary>契約が存在しない台帳 key の拒否</summary>
    [Test]
    public async Task Contract_violations_reject_stale_ledger_keys()
    {
        var closure = new LoadedSolutionClosure([], [], []);
        const string stale = "Missing.Assembly::Missing.Domain.IPolicy";
        var ledger = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [stale] = "存在しない契約",
        };

        var violations = PurePolicyConformance.ContractViolations(closure, ledger);

        await Assert.That(violations.Count).IsEqualTo(1);
        await Assert.That(violations[0].Contains("未使用台帳", StringComparison.Ordinal)).IsTrue();
        await Assert.That(violations[0].Contains(stale, StringComparison.Ordinal)).IsTrue();
    }
}
