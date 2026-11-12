using EffectSystem.Domain;
using EffectSystem.Testing.Callees;
using EffectSystem.Testing.Delegates;
using EffectSystem.Testing.Policies;
using EffectSystem.Testing.Reflection;
using EffectSystem.Testing.Scanning;
using EffectSystem.Testing.Unsafe;
using TUnit.Core;
using TypeModeling.Domain;

namespace EffectSystem.Testing.Tests;

/// <summary>EffectSystem 純粋核の自己監査</summary>
public sealed partial class SelfAuditTests
{
    /// <summary>EffectSystem 純粋核で review 済みの delegate 宣言台帳</summary>
    private static readonly string[] AllowedDelegateDeclarations =
    [
        "Field::EffectSystem.Domain.Effect`3::_run",
        "Local::EffectSystem.Domain.Effect`3::Run`0(3)::run",
        "Local::EffectSystem.Domain.EffectFailureHandling::MapFailure`4(2)::run",
        "Local::EffectSystem.Domain.EffectFailureHandling::Recover`3(2)::run",
        "Local::EffectSystem.Domain.EffectFailureHandling::WidenFailure`4(2)::run",
        "Local::EffectSystem.Domain.EffectMapping::Map`4(2)::run",
        "Local::EffectSystem.Domain.EffectProvision::Provide`3(2)::run",
        "Local::EffectSystem.Domain.EffectSequencing::Bind`4(2)::run",
        "Method::EffectSystem.Domain.Effect`3::RequireRun`0(0)",
        "Parameter::EffectSystem.Domain.EffectContext`2::AcquireRelease`2(3)::release",
        "Parameter::EffectSystem.Domain.EffectContext`2::Sync`1(1)::compute",
        "Parameter::EffectSystem.Domain.EffectContext`2::Try`1(2)::body",
        "Parameter::EffectSystem.Domain.EffectContext`2::Try`1(2)::onError",
        "Parameter::EffectSystem.Domain.EffectFailureHandling::MapFailure`4(2)::selector",
        "Parameter::EffectSystem.Domain.EffectMapping::Map`4(2)::selector",
        "Parameter::EffectSystem.Domain.EffectMapping::Select`4(2)::selector",
        "Parameter::EffectSystem.Domain.EffectResourceRelease::Release`1(3)::release",
        "Parameter::EffectSystem.Domain.EffectResourceRelease::UseThenRelease`4(6)::release",
        "Parameter::EffectSystem.Domain.EffectRuntime`1::Execute`2(6)::onDeadlineExceeded",
        "Parameter::EffectSystem.Domain.EffectRuntime`1::ResolveCancellation`2(6)::onDeadlineExceeded",
        "Parameter::EffectSystem.Domain.EffectRuntime`1::Run`2(4)::onDeadlineExceeded",
        "Parameter::EffectSystem.Domain.EffectSequencing::SelectMany`5(3)::project",
        "Parameter::EffectSystem.Domain.Effect`3::.ctor`0(1)::run",
    ];

    /// <summary>EffectSystem 出荷 IL と閉世界台帳の適合</summary>
    [Test]
    public void EffectSystem_library_conforms_to_the_closed_world_metadata_ledger()
    {
        var scan = new MetadataCalleeScan(
            [typeof(Effect<,,>).Assembly.Location],
            ["EffectSystem"]);
        var violations = MetadataCalleeConformance.Violations(scan, LibraryMetadataLedger);

        RequireNoViolations("EffectSystem 出荷 IL の閉世界台帳", violations);
    }

    /// <summary>EffectSystem 純粋核と delegate 台帳の適合</summary>
    [Test]
    public void EffectSystem_pure_core_conforms_to_the_delegate_ledger()
    {
        var scan = SourceScan();
        var declarationViolations = DelegateLedgerConformance.DeclarationViolations(
            scan,
            AllowedDelegateDeclarations);
        var useSiteViolations = DelegateLedgerConformance.UseSiteViolations(
            scan,
            new Dictionary<string, string>(StringComparer.Ordinal));

        RequireNoViolations("EffectSystem 純粋核の delegate 宣言台帳", declarationViolations);
        RequireNoViolations("EffectSystem 純粋核の delegate use-site 台帳", useSiteViolations);
    }

    /// <summary>EffectSystem 純粋核と純粋方針台帳の適合</summary>
    [Test]
    public void EffectSystem_pure_core_conforms_to_the_pure_policy_ledgers()
    {
        var scan = SourceScan();
        var declarationLedger = new Dictionary<string, string>(StringComparer.Ordinal);
        var useSiteLedger = new Dictionary<string, string>(StringComparer.Ordinal);
        var declarationViolations = PurePolicyConformance.DeclarationViolations(
            scan,
            declarationLedger);
        var useSiteViolations = PurePolicyConformance.UseSiteViolations(
            scan,
            useSiteLedger);

        RequireNoViolations(
            "EffectSystem 純粋核の純粋方針宣言・use-site 台帳",
            declarationViolations.Concat(useSiteViolations).ToArray());
    }

    /// <summary>EffectSystem 純粋核と reflection 終端規則の適合</summary>
    [Test]
    public void EffectSystem_pure_core_conforms_to_the_reflection_termination_rules()
    {
        var violations = ReflectionTerminationConformance.Violations(SourceScan());

        RequireNoViolations("EffectSystem 純粋核の reflection 終端規則", violations);
    }

    /// <summary>EffectSystem 純粋核と unsafe 終端規則の適合</summary>
    [Test]
    public void EffectSystem_pure_core_conforms_to_the_unsafe_termination_rules()
    {
        var violations = UnsafeTerminationConformance.Violations(SourceScan());

        RequireNoViolations("EffectSystem 純粋核の unsafe 終端規則", violations);
    }

    /// <summary>EffectSystem 純粋核の source 走査指定</summary>
    /// <returns>EffectSystem source と TypeModeling reference の走査指定</returns>
    private static PureCoreSourceScan SourceScan()
    {
        var repoRoot = RepoRoot();
        return new PureCoreSourceScan(
            repoRoot,
            typeof(Effect<,,>).Assembly.GetName().Name ??
                throw new InvalidOperationException("EffectSystem assembly 名がない"),
            [Path.Combine(repoRoot, "src", "EffectSystem")],
            ["bin", "obj", "infrastructure"],
            [typeof(ClosedAttribute).Assembly.Location]);
    }
}
