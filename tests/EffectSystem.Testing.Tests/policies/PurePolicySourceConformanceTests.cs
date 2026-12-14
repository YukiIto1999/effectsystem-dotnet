using EffectSystem.Testing.Policies;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Policies;

/// <summary>純粋方針の宣言面と use-site 台帳の適合判定</summary>
public sealed class PurePolicySourceConformanceTests
{
    private const string Assembly = "EffectSystem.Testing.PurePolicySourceProbe";
    private const string ConsumerUse =
        "Probe.Application.Consumer::Use`0("
        + "value:global::Probe.Domain.IScorePolicy,"
        + "value:global::System.Collections.Generic.IComparer<global::System.Int32>)";
    private const string SeamConstructor =
        "Probe.Application.Seam::.ctor`0("
        + "value:global::Probe.Domain.IScorePolicy,"
        + "value:global::System.Collections.Generic.IComparer<global::System.Int32>)";

    /// <summary>source-owned policy と framework comparer の全宣言の台帳化</summary>
    [Test]
    public async Task Declaration_violations_inventory_policy_and_comparer_seams()
    {
        using var probe = new PurePolicySourceProbe(
            Assembly,
            PurePolicySourceProbeSources.PolicySeams
        );

        var violations = PurePolicyConformance.DeclarationViolations(
            probe.Scan,
            DeclarationLedger()
        );

        await Assert.That(violations).IsEmpty();
    }

    /// <summary>同じ宣言の台帳 key の、source の相対 path からの独立</summary>
    [Test]
    public async Task Declaration_ledger_keys_are_independent_of_relative_source_paths()
    {
        using var first = new PurePolicySourceProbe(
            Assembly,
            PurePolicySourceProbeSources.PolicySeams,
            "first/PolicySeams.cs"
        );
        using var second = new PurePolicySourceProbe(
            Assembly,
            PurePolicySourceProbeSources.PolicySeams,
            "nested/second/PolicySeams.cs"
        );
        var ledger = DeclarationLedger();

        var firstViolations = PurePolicyConformance.DeclarationViolations(first.Scan, ledger);
        var secondViolations = PurePolicyConformance.DeclarationViolations(second.Scan, ledger);

        await Assert.That(firstViolations.Concat(secondViolations)).IsEmpty();
    }

    /// <summary>宣言面走査外の policy と comparer 参照の台帳化</summary>
    [Test]
    public async Task Use_site_violations_inventory_external_policy_and_comparer_surfaces()
    {
        using var probe = new PurePolicySourceProbe(
            Assembly,
            PurePolicySourceProbeSources.PolicySeams
        );
        var ledger = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [$"{Assembly}::Property::Probe.Infrastructure.ExternalPolicy::Comparer"] =
                "Infrastructure comparer factory",
            [$"{Assembly}::Property::Probe.Infrastructure.ExternalPolicy::Policy"] =
                "Infrastructure policy factory",
        };

        var violations = PurePolicyConformance.UseSiteViolations(probe.Scan, ledger);

        await Assert.That(violations).IsEmpty();
    }

    /// <summary>宣言台帳と use-site 台帳の空理由と stale key の拒否</summary>
    [Test]
    public async Task Source_violations_reject_empty_justifications_and_stale_keys()
    {
        using var probe = new PurePolicySourceProbe(Assembly, PurePolicySourceProbeSources.Empty);
        const string stale = Assembly + "::Field::Probe.Application.Empty::Missing";
        var ledger = new Dictionary<string, string>(StringComparer.Ordinal) { [stale] = " " };

        var violations = PurePolicyConformance
            .DeclarationViolations(probe.Scan, ledger)
            .Concat(PurePolicyConformance.UseSiteViolations(probe.Scan, ledger))
            .ToArray();

        await Assert
            .That(
                violations.Count(violation =>
                    violation.Contains("未使用台帳", StringComparison.Ordinal)
                )
            )
            .IsEqualTo(2);
        await Assert
            .That(
                violations.Count(violation =>
                    violation.Contains("根拠なし", StringComparison.Ordinal)
                )
            )
            .IsEqualTo(2);
    }

    /// <summary>自身を値引数に取る方針の有限な分類</summary>
    [Test]
    public async Task Declaration_violations_classify_recursive_policy_surfaces_finitely()
    {
        using var probe = new PurePolicySourceProbe(
            Assembly,
            PurePolicySourceProbeSources.RecursivePolicy
        );
        var ledger = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [
                $"{Assembly}::Parameter::Probe.Application.Consumer::Use`0("
                    + "value:global::Probe.Domain.IRecursivePolicy)::policy"
            ] = "再帰する値変換方針",
            [
                $"{Assembly}::Parameter::Probe.Domain.IRecursivePolicy::Score`0("
                    + "value:global::Probe.Domain.IRecursivePolicy,"
                    + "value:global::System.Int32)::next"
            ] = "再帰する contract 入力",
        };

        var violations = PurePolicyConformance.DeclarationViolations(probe.Scan, ledger);

        await Assert.That(violations).IsEmpty();
    }

    /// <summary>構築済み outer の型引数にある方針の宣言面での検出</summary>
    [Test]
    public async Task Declaration_violations_traverse_constructed_containing_types()
    {
        using var probe = new PurePolicySourceProbe(
            Assembly,
            PurePolicyConstructedContainingProbeSources.Policy
        );

        var violations = PurePolicyConformance.DeclarationViolations(
            probe.Scan,
            new Dictionary<string, string>(StringComparer.Ordinal)
        );

        await Assert
            .That(
                violations.Count(violation =>
                    violation.Contains("台帳外", StringComparison.Ordinal)
                )
            )
            .IsEqualTo(2);
    }

    /// <summary>構築済み outer の型引数にある方針の走査外参照での検出</summary>
    [Test]
    public async Task Use_site_violations_traverse_constructed_containing_types()
    {
        using var probe = new PurePolicySourceProbe(
            Assembly,
            PurePolicyConstructedContainingProbeSources.Policy
        );

        var violations = PurePolicyConformance.UseSiteViolations(
            probe.Scan,
            new Dictionary<string, string>(StringComparer.Ordinal)
        );

        await Assert
            .That(
                violations.Count(violation =>
                    violation.Contains("台帳外", StringComparison.Ordinal)
                )
            )
            .IsEqualTo(1);
    }

    /// <summary>member 型の constructed outer に能力を隠す方針の拒否</summary>
    [Test]
    public async Task Declaration_violations_reject_capabilities_in_member_containing_types()
    {
        using var probe = new PurePolicySourceProbe(
            Assembly,
            PurePolicyConstructedContainingProbeSources.CapabilitySurface
        );
        var ledger = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [
                $"{Assembly}::Parameter::Probe.Application.Consumer::Use`0("
                    + "value:global::Probe.Domain.IPolicy)::policy"
            ] = "constructed outer に能力を隠す方針",
        };

        var violations = PurePolicyConformance.DeclarationViolations(probe.Scan, ledger);

        await Assert
            .That(
                violations.Count(violation =>
                    violation.Contains("未使用台帳", StringComparison.Ordinal)
                )
            )
            .IsEqualTo(1);
    }

    /// <summary>non-generic outer interface を持つ member 型の方針面としての許可</summary>
    [Test]
    public async Task Declaration_violations_allow_non_generic_containing_interfaces()
    {
        using var probe = new PurePolicySourceProbe(
            Assembly,
            PurePolicyConstructedContainingProbeSources.NonGenericInterfaceSurface
        );
        var ledger = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [
                $"{Assembly}::Parameter::Probe.Application.Consumer::Use`0("
                    + "value:global::Probe.Domain.IPolicy)::policy"
            ] = "non-generic outer が収容する値型を使う方針",
        };

        var violations = PurePolicyConformance.DeclarationViolations(probe.Scan, ledger);

        await Assert.That(violations).IsEmpty();
    }

    private static Dictionary<string, string> DeclarationLedger() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [$"{Assembly}::Local::{ConsumerUse}::externalComparer"] = "外部 comparer の局所束縛",
            [$"{Assembly}::Local::{ConsumerUse}::externalPolicy"] = "外部 policy の局所束縛",
            [$"{Assembly}::Parameter::{ConsumerUse}::comparer"] = "comparer 引数",
            [$"{Assembly}::Parameter::{ConsumerUse}::policy"] = "policy 引数",
            [$"{Assembly}::Parameter::{SeamConstructor}::Comparer"] = "comparer record 面",
            [$"{Assembly}::Parameter::{SeamConstructor}::Policy"] = "policy record 面",
        };
}
