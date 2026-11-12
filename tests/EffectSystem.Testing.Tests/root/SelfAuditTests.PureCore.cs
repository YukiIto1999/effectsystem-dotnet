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
        "Local::EffectSystem.Domain.EffectFailureHandling::MapFailure`4(2)::run",
        "Local::EffectSystem.Domain.EffectFailureHandling::Recover`3(2)::run",
        "Local::EffectSystem.Domain.EffectFailureHandling::WidenFailure`4(2)::run",
        "Local::EffectSystem.Domain.EffectMapping::Map`4(2)::run",
        "Local::EffectSystem.Domain.EffectProvision::Provide`3(2)::run",
        "Local::EffectSystem.Domain.EffectSequencing::Bind`4(2)::run",
        "Local::EffectSystem.Domain.EffectTimeout::Timeout`3(3)::run",
        "Method::EffectSystem.Domain.Effect`3::RequireRun`0(0)",
        "Parameter::EffectSystem.Domain.EffectContext`2::AcquireRelease`2(3)::release",
        "Parameter::EffectSystem.Domain.EffectContext`2::Sync`1(1)::compute",
        "Parameter::EffectSystem.Domain.EffectContext`2::Try`1(2)::body",
        "Parameter::EffectSystem.Domain.EffectContext`2::Try`1(2)::onError",
        "Parameter::EffectSystem.Domain.EffectFailureHandling::MapFailure`4(2)::selector",
        "Parameter::EffectSystem.Domain.EffectMapping::Map`4(2)::selector",
        "Parameter::EffectSystem.Domain.EffectMapping::Select`4(2)::selector",
        "Parameter::EffectSystem.Domain.EffectResourceRelease::Release`1(2)::release",
        "Parameter::EffectSystem.Domain.EffectResourceRelease::UseThenRelease`4(5)::release",
        "Parameter::EffectSystem.Domain.EffectSequencing::SelectMany`5(3)::project",
        "Parameter::EffectSystem.Domain.EffectTimeout::Timeout`3(3)::onTimeout",
        "Parameter::EffectSystem.Domain.Effect`3::.ctor`0(1)::run",
    ];

    /// <summary>EffectSystem 出荷 IL と閉世界台帳の適合</summary>
    [Test]
    public void EffectSystem_library_conforms_to_the_closed_world_metadata_ledger()
    {
        var scan = new MetadataCalleeScan(
            [typeof(Effect<,,>).Assembly.Location],
            ["EffectSystem"]);
        var ledger = MetadataCalleeLedger.CompilerScaffolding.Add(
            uniformTypes:
            [
                // record equality と hash code の決定的な lowering 足場
                "System.Collections.Generic.EqualityComparer`1",
                // generic foreach の列挙 lowering 契約
                "System.Collections.Generic.IEnumerable`1",
                // generic foreach の反復 lowering 契約
                "System.Collections.Generic.IEnumerator`1",
                // Traverse が結果を順序どおり集約する in-memory list
                "System.Collections.Generic.List`1",
                // 不正な制御分岐を表す決定的な例外
                "System.InvalidOperationException",
                // record の文字列表現を構築する決定的な lowering 足場
                "System.Text.StringBuilder",
            ],
            mixedTypes:
            [
                // 例外の構築面だけを許可する型
                "System.Exception",
                // 採番を持つため値 member だけを許可する型
                "System.Guid",
                // 取り消しの伝播面だけを許可する型
                "System.Threading.CancellationToken",
                // 取り消しの発火面を持つため signaling member だけを許可する型
                "System.Threading.CancellationTokenSource",
            ],
            mixedTypeMembers:
            [
                // 専用の欠陥型が message を渡して基底例外を構築する決定的な呼び出し
                "System.Exception::.ctor",
                // 空識別子を表す決定的な値
                "System.Guid::Empty",
                // 識別子の決定的な値同一性比較
                "System.Guid::op_Equality",
                // Timeout combinator が上限由来の取り消しを弁別するプロセス内 flag 読み
                "System.Threading.CancellationToken::get_IsCancellationRequested",
                // Timeout combinator が上限を協調的取り消しへ写すプロセス内 signaling(時刻値の観測なし)
                "System.Threading.CancellationTokenSource::CancelAfter",
                // Timeout combinator が外来の取り消しと上限を束ねる link の生成
                "System.Threading.CancellationTokenSource::CreateLinkedTokenSource",
                // Timeout combinator が上限由来の取り消しを弁別するプロセス内 flag 読み
                "System.Threading.CancellationTokenSource::get_IsCancellationRequested",
                // link した source から渡す token の読み
                "System.Threading.CancellationTokenSource::get_Token",
            ]);

        var violations = MetadataCalleeConformance.Violations(scan, ledger);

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
