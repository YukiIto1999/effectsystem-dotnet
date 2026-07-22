using EffectSystem.Testing.Delegates;
using EffectSystem.Testing.Scanning;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Delegates;

/// <summary>delegate 宣言台帳の適合判定</summary>
public sealed class DelegateLedgerConformanceTests
{
    /// <summary>値返し delegate 宣言の全アンカー検出</summary>
    [Test]
    public async Task Declaration_violations_include_every_value_returning_seam_and_exclude_effect_seams()
    {
        using var probe = new DelegateLedgerProbe(DelegateLedgerProbeSources.DeclarationSeams);

        var violations = DelegateLedgerConformance.DeclarationViolations(
            probe.Scan,
            [
                "Event::Probe.Application.SignatureSeams::UndeclaredCustomEvent",
                "Event::Probe.Application.SignatureSeams::UndeclaredEvent",
                "Method::Probe.Application.SignatureSeams::Make`0(0)",
                "Method::Probe.Application.SignatureSeams::UndeclaredLocal`0(0)",
                "Method::Probe.Application.SignatureSeams::op_Addition`0(2)",
                "Method::Probe.Application.SignatureSeams::op_Implicit`0(1)",
                "NamedType::Probe.Application::UndeclaredDelegate",
                "Parameter::Probe.Application.Seam::.ctor`0(4)::Nested",
                "Parameter::Probe.Application.Seam::.ctor`0(4)::Undeclared",
                "Property::Probe.Application.SignatureSeams::Item",
            ]);

        await Assert.That(violations).IsEmpty();
    }

    /// <summary>走査外の値返し delegate 面の全参照検出</summary>
    [Test]
    public async Task Use_site_violations_include_external_value_surfaces_and_exclude_effect_shaped_surfaces()
    {
        using var probe = new DelegateLedgerProbe(DelegateLedgerProbeSources.UseSiteSeams);

        var violations = DelegateLedgerConformance.UseSiteViolations(
            probe.Scan,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["Field::Probe.Infrastructure.ExternalSeams::PredicateField"] = "値返し field",
                ["Method::Probe.Infrastructure.ExternalSeams::MakePredicate`0(0)"] =
                    "値返し delegate factory",
                ["Method::Probe.Infrastructure.ExternalSeams::Predicate`0(1)"] =
                    "値返し method group",
                ["Property::Probe.Infrastructure.ExternalSeams::Item"] = "値返し indexer",
                ["Property::Probe.Infrastructure.ExternalSeams::PredicateProperty"] =
                    "値返し property",
                ["Property::System.Lazy`1::Value"] = "遅延値の実行境界",
            });

        await Assert.That(violations).IsEmpty();
    }

    /// <summary>宣言台帳の未使用 key 検出</summary>
    [Test]
    public async Task Declaration_violations_reject_stale_ledger_keys()
    {
        using var probe = new DelegateLedgerProbe(DelegateLedgerProbeSources.Empty);
        const string stale = "Field::Probe.Application.Empty::Missing";

        var violations = DelegateLedgerConformance.DeclarationViolations(probe.Scan, [stale]);

        await Assert.That(violations.Count).IsEqualTo(1);
        await Assert.That(violations[0].Contains("未使用台帳", StringComparison.Ordinal)).IsTrue();
        await Assert.That(violations[0].Contains(stale, StringComparison.Ordinal)).IsTrue();
    }

    /// <summary>use-site 台帳の未使用 key 検出</summary>
    [Test]
    public async Task Use_site_violations_reject_stale_ledger_keys()
    {
        using var probe = new DelegateLedgerProbe(DelegateLedgerProbeSources.Empty);
        const string stale = "Method::Probe.Infrastructure.External::Missing`0(0)";
        var ledger = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [stale] = "存在しない seam",
        };

        var violations = DelegateLedgerConformance.UseSiteViolations(probe.Scan, ledger);

        await Assert.That(violations.Count).IsEqualTo(1);
        await Assert.That(violations[0].Contains("未使用台帳", StringComparison.Ordinal)).IsTrue();
        await Assert.That(violations[0].Contains(stale, StringComparison.Ordinal)).IsTrue();
    }

    /// <summary>追加純粋 namespace にある宣言の検出</summary>
    [Test]
    public async Task Additional_pure_namespaces_include_flat_namespace_declarations()
    {
        using var outside = new DelegateLedgerProbe(DelegateLedgerProbeSources.AdditionalPureNamespace);
        using var included = new DelegateLedgerProbe(
            DelegateLedgerProbeSources.AdditionalPureNamespace,
            ["Probe.Flat"]);

        var outsideViolations = DelegateLedgerConformance.DeclarationViolations(outside.Scan, []);
        var includedViolations = DelegateLedgerConformance.DeclarationViolations(
            included.Scan,
            ["Property::Probe.Flat.FlatSeam::Predicate"]);

        await Assert.That(outsideViolations).IsEmpty();
        await Assert.That(includedViolations).IsEmpty();
    }

    /// <summary>constructed generic の delegate 面検出</summary>
    [Test]
    public async Task Use_site_violations_apply_constructed_generic_type_substitutions()
    {
        using var probe = new DelegateLedgerProbe(DelegateLedgerProbeSources.ConstructedGenericUseSites);

        var violations = DelegateLedgerConformance.UseSiteViolations(
            probe.Scan,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["Field::Probe.Infrastructure.GenericSeams`1::Field"] = "constructed field",
                ["Method::Probe.Infrastructure.GenericFactory::Make`1(0)"] =
                    "constructed factory",
                ["Property::Probe.Infrastructure.GenericSeams`1::Item"] =
                    "constructed indexer",
                ["Property::Probe.Infrastructure.GenericSeams`1::Property"] =
                    "constructed property",
            });

        await Assert.That(violations).IsEmpty();
    }

    /// <summary>escaped nameof method 内の delegate 参照検出</summary>
    [Test]
    public async Task Use_site_violations_do_not_treat_escaped_nameof_methods_as_the_nameof_operator()
    {
        using var probe = new DelegateLedgerProbe(DelegateLedgerProbeSources.EscapedNameOfUseSite);

        var violations = DelegateLedgerConformance.UseSiteViolations(
            probe.Scan,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["Field::Probe.Infrastructure.EscapedNameOfSeam::PredicateField"] =
                    "escaped nameof callee",
            });

        await Assert.That(violations).IsEmpty();
    }

    /// <summary>非同期型と同名の通常値を返す method group 検出</summary>
    [Test]
    public async Task Use_site_violations_exclude_only_top_level_Task_and_ValueTask_arities()
    {
        using var probe = new DelegateLedgerProbe(DelegateLedgerProbeSources.TaskNameImpostorUseSites);

        var violations = DelegateLedgerConformance.UseSiteViolations(
            probe.Scan,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["Method::Probe.Infrastructure.TaskNameImpostorSeams::FakeArityValueTask`0(0)"] =
                    "framework 型と arity が異なる値",
                ["Method::Probe.Infrastructure.TaskNameImpostorSeams::FakeNestedTask`0(0)"] =
                    "framework 型と包含型が異なる値",
            });

        await Assert.That(violations).IsEmpty();
    }

    /// <summary>source path 移動に対する宣言 key の不変性</summary>
    [Test]
    public async Task Declaration_keys_are_stable_when_only_the_source_path_changes()
    {
        const string sdkImplicitUsings = """
            global using System;
            global using System.Collections.Generic;
            global using System.IO;
            global using System.Linq;
            global using System.Net.Http;
            global using System.Threading;
            global using System.Threading.Tasks;
            """;
        using var original = new DelegateLedgerProbe(
            DelegateLedgerProbeSources.DeclarationSeams,
            relativeSourcePath: "original/DelegateSeam.cs");
        using var moved = new DelegateLedgerProbe(
            DelegateLedgerProbeSources.DeclarationSeams,
            relativeSourcePath: "moved/RenamedSeam.cs");

        var originalDeclarations = DelegateDeclarationScanner.Scan(
                PureCoreSourceCompilation.Create(original.Scan),
                original.Scan);
        var movedDeclarations = DelegateDeclarationScanner.Scan(
                PureCoreSourceCompilation.Create(moved.Scan),
                moved.Scan);
        var originalKeys = originalDeclarations
            .Select(declaration => declaration.Key)
            .ToArray();
        var movedKeys = movedDeclarations
            .Select(declaration => declaration.Key)
            .ToArray();
        var explicitGlobalUsings = new PureCoreSourceScan(
            original.Scan.RepoRoot,
            original.Scan.SourceRoots,
            original.Scan.ExcludedPathSegments,
            original.Scan.ReferenceAssemblyPaths,
            original.Scan.AdditionalPureNamespaces,
            globalUsings: string.Empty);

        await Assert.That(originalKeys.SequenceEqual(movedKeys)).IsTrue();
        await Assert.That(original.Scan.GlobalUsings).IsEqualTo(sdkImplicitUsings);
        await Assert.That(explicitGlobalUsings.GlobalUsings).IsEmpty();
        await Assert.That(originalDeclarations.All(declaration =>
            declaration.Display.Contains(
                " <- original/DelegateSeam.cs:",
                StringComparison.Ordinal))).IsTrue();
        await Assert.That(movedDeclarations.All(declaration =>
            declaration.Display.Contains(
                " <- moved/RenamedSeam.cs:",
                StringComparison.Ordinal))).IsTrue();
    }
}
