using EffectSystem.Testing.Policies;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Policies;

/// <summary>constructed 純粋方針 surface の契約適合判定</summary>
public sealed class PurePolicyConstructedSurfaceConformanceTests
{
    /// <summary>能力型を閉じ込めた継承と nested generic 方針の拒否</summary>
    [Test]
    public async Task Contract_violations_reject_constructed_capability_surfaces()
    {
        using var probe = PurePolicyClosureProbe.Create(
            PurePolicyImplementationProbe.ConstructedSurfaceInterfaces
        );

        var violations = PurePolicyConformance.ContractViolations(
            probe.Closure,
            ConstructedSurfaceLedger()
        );

        await Assert
            .That(
                violations.Count(violation =>
                    violation.Contains("過剰台帳", StringComparison.Ordinal)
                )
            )
            .IsEqualTo(4);
        await Assert
            .That(
                violations.Any(violation =>
                    violation.Contains("ILeakyPolicy", StringComparison.Ordinal)
                )
            )
            .IsTrue();
        await Assert
            .That(
                violations.Any(violation =>
                    violation.Contains("ILeakyNestedPolicy", StringComparison.Ordinal)
                )
            )
            .IsTrue();
        await Assert
            .That(
                violations.Any(violation =>
                    violation.Contains("ILeakyMemberPolicy", StringComparison.Ordinal)
                )
            )
            .IsTrue();
        await Assert
            .That(
                violations.Any(violation =>
                    violation.Contains("IContainerMemberPolicy", StringComparison.Ordinal)
                )
            )
            .IsFalse();
        await Assert
            .That(
                violations.Any(violation =>
                    violation.Contains("ILeakyMemberConstraintPolicy", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }

    /// <summary>constructed surface の自己申告を足した契約台帳</summary>
    /// <returns>probe の方針を申告した台帳</returns>
    private static Dictionary<string, string> ConstructedSurfaceLedger()
    {
        var ledger = PurePolicyClosureProbe
            .ContractLedger()
            .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
        ledger["Probe.Policy.Implementations::Probe.Domain.IGenericPolicy`1"] =
            "generic 値変換方針";
        ledger["Probe.Policy.Implementations::Probe.Domain.GenericOuter`1+INestedPolicy"] =
            "nested generic 値変換方針";
        ledger["Probe.Policy.Implementations::Probe.Domain.ILeakyPolicy"] =
            "constructed 能力型を隠す自己申告";
        ledger["Probe.Policy.Implementations::Probe.Domain.ILeakyNestedPolicy"] =
            "constructed outer 能力型を隠す自己申告";
        ledger["Probe.Policy.Implementations::Probe.Domain.ILeakyMemberPolicy"] =
            "member 型の constructed outer に能力型を隠す自己申告";
        ledger["Probe.Policy.Implementations::Probe.Domain.IContainerMemberPolicy"] =
            "non-generic outer が収容する値型を使う方針";
        ledger["Probe.Policy.Implementations::Probe.Domain.ILeakyMemberConstraintPolicy"] =
            "member 型の original constraint に能力型を隠す自己申告";
        return ledger;
    }
}
