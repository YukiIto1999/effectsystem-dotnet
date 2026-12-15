using EffectSystem.Testing.Policies;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Policies;

/// <summary>方針 surface の能力型再帰に対する分類整合</summary>
public sealed class PurePolicyRecursiveCapabilityConformanceTests
{
    /// <summary>ゼロ引数の同期能力を引数に取る方針の、source と reflection での拒否</summary>
    [Test]
    public async Task Source_and_reflection_reject_zero_argument_capability_parameters()
    {
        using var source = new PurePolicySourceProbe(
            "Probe.Policy.RecursiveCapability",
            PurePolicyDerivedInterfaceProbeSources.ZeroArgumentCapabilityParameter
        );
        using var reflection = PurePolicyClosureProbe.Create(
            PurePolicyImplementationProbe.ZeroArgumentCapabilityParameter
        );
        var ledger = new Dictionary<string, string>(
            PurePolicyClosureProbe.ContractLedger(),
            StringComparer.Ordinal
        );
        ledger["Probe.Policy.Implementations::Probe.Domain.IPolicy"] =
            "同期能力を引数に取る方針の自己申告";

        var sourceViolations = PurePolicyConformance.DeclarationViolations(
            source.Scan,
            new Dictionary<string, string>(StringComparer.Ordinal)
        );
        var reflectionViolations = PurePolicyConformance.ContractViolations(
            reflection.Closure,
            ledger
        );

        await Assert.That(sourceViolations).IsEmpty();
        await Assert
            .That(
                reflectionViolations.Count(violation =>
                    violation.Contains("過剰台帳", StringComparison.Ordinal)
                )
            )
            .IsEqualTo(1);
        await Assert
            .That(
                reflectionViolations.Any(violation =>
                    violation.Contains("Probe.Domain.IPolicy", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }
}
