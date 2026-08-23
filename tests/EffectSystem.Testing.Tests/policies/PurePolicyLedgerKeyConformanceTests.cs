using EffectSystem.Testing.Policies;
using EffectSystem.Testing.Scanning;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Policies;

/// <summary>純粋方針台帳 key の overload 同一性</summary>
public sealed class PurePolicyLedgerKeyConformanceTests
{
    private const string Assembly = "Probe.Policy.Overloads";

    /// <summary>引数型、ref-kind、indexer 引数を別の宣言 key にすること</summary>
    [Test]
    public async Task Declaration_keys_include_canonical_parameter_signatures()
    {
        using var probe = new PurePolicySourceProbe(
            Assembly,
            PurePolicySourceProbeSources.OverloadedPolicySurfaces);

        var keys = DeclarationKeys(probe.Scan);

        await Assert.That(keys).IsEquivalentTo(DeclarationLedger().Keys);
        await Assert.That(keys.Distinct(StringComparer.Ordinal).Count())
            .IsEqualTo(5);
    }

    /// <summary>走査外 overload をそれぞれ独立した use-site 台帳項目にすること</summary>
    [Test]
    public async Task Use_site_keys_include_canonical_parameter_signatures()
    {
        using var probe = new PurePolicySourceProbe(
            Assembly,
            PurePolicySourceProbeSources.OverloadedPolicySurfaces);

        var violations = PurePolicyConformance.UseSiteViolations(
            probe.Scan,
            UseSiteLedger());

        await Assert.That(violations).IsEmpty();
    }

    /// <summary>overload key の source path からの独立と、assembly identity での区別</summary>
    [Test]
    public async Task Overload_keys_are_path_independent_and_assembly_scoped()
    {
        using var original = new PurePolicySourceProbe(
            Assembly,
            PurePolicySourceProbeSources.OverloadedPolicySurfaces,
            "original/PolicySurfaces.cs");
        using var moved = new PurePolicySourceProbe(
            Assembly,
            PurePolicySourceProbeSources.OverloadedPolicySurfaces,
            "moved/PolicySurfaces.cs");
        using var otherAssembly = new PurePolicySourceProbe(
            "Probe.Policy.Other",
            PurePolicySourceProbeSources.OverloadedPolicySurfaces);

        var originalKeys = DeclarationKeys(original.Scan);
        var movedKeys = DeclarationKeys(moved.Scan);
        var otherKeys = DeclarationKeys(otherAssembly.Scan);

        await Assert.That(originalKeys.SequenceEqual(movedKeys)).IsTrue();
        await Assert.That(originalKeys.Intersect(
            otherKeys,
            StringComparer.Ordinal)).IsEmpty();
        await Assert.That(originalKeys.Select(WithoutAssembly)).IsEquivalentTo(
            otherKeys.Select(WithoutAssembly));
    }

    /// <summary>変換演算子の戻り値型での区別</summary>
    [Test]
    public async Task Conversion_keys_include_canonical_return_types()
    {
        using var probe = new PurePolicySourceProbe(
            Assembly,
            PurePolicySourceProbeSources.ConversionPolicySurfaces);

        var keys = DeclarationFacts(probe.Scan)
            .Select(fact => fact.Key)
            .ToArray();

        await Assert.That(keys).IsEquivalentTo(
        [
            $"{Assembly}::Method::Probe.Application.Source::op_Implicit`0(" +
            "value:global::Probe.Application.Source)->" +
            "global::Probe.Application.FirstHolder<global::Probe.Domain.IPolicy>",
            $"{Assembly}::Method::Probe.Application.Source::op_Implicit`0(" +
            "value:global::Probe.Application.Source)->" +
            "global::Probe.Application.SecondHolder<global::Probe.Domain.IPolicy>",
        ]);
    }

    /// <summary>異なる symbol の同一 key を許可台帳一件で認可しないこと</summary>
    [Test]
    public async Task Source_ledger_rejects_symbol_key_collisions()
    {
        using var probe = new PurePolicySourceProbe(
            Assembly,
            PurePolicySourceProbeSources.ConversionPolicySurfaces);
        const string collision = Assembly + "::collision";
        var facts = DeclarationFacts(probe.Scan)
            .Select(fact => fact with { Key = collision })
            .ToArray();
        var ledger = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [collision] = "一件だけの許可",
        };

        var violations = PurePolicySourceLedger.Violations(
            facts,
            ledger,
            "純粋方針台帳");

        await Assert.That(violations.Count).IsEqualTo(1);
        await Assert.That(violations[0].Contains(
            "key 衝突",
            StringComparison.Ordinal)).IsTrue();
    }

    private static string[] DeclarationKeys(PureCoreSourceScan scan) =>
        DeclarationFacts(scan)
            .Select(fact => fact.Key)
            .ToArray();

    private static IReadOnlyList<PurePolicySourceFact> DeclarationFacts(
        PureCoreSourceScan scan) =>
        PurePolicyDeclarationScanner.Scan(
                PureCoreSourceCompilation.Create(scan),
                scan);

    private static Dictionary<string, string> DeclarationLedger() =>
        Ledger("Probe.Application.DeclarationFactory",
            "Probe.Application.DeclarationIndexers");

    private static Dictionary<string, string> UseSiteLedger() =>
        Ledger("Probe.Infrastructure.ExternalFactory",
            "Probe.Infrastructure.ExternalIndexers");

    private static Dictionary<string, string> Ledger(
        string factory,
        string indexers) =>
        new(StringComparer.Ordinal)
        {
            [$"{Assembly}::Method::{factory}::Get`0(value:global::System.Int32)"] =
                "値引数 overload",
            [$"{Assembly}::Method::{factory}::Get`0(value:global::System.String)"] =
                "型違い overload",
            [$"{Assembly}::Method::{factory}::Get`0(ref:global::System.Int32)"] =
                "ref overload",
            [$"{Assembly}::Property::{indexers}::Item(value:global::System.Int32)"] =
                "整数 indexer",
            [$"{Assembly}::Property::{indexers}::Item(value:global::System.String)"] =
                "文字列 indexer",
        };

    private static string WithoutAssembly(string key) =>
        key[(key.IndexOf("::", StringComparison.Ordinal) + 2)..];
}
