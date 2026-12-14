using EffectSystem.Testing.Policies;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Policies;

/// <summary>構築済み member 型の original constraint 適合判定</summary>
public sealed class PurePolicyConstructedTypeConstraintConformanceTests
{
    private const string Assembly = "EffectSystem.Testing.PurePolicySourceProbe";

    /// <summary>具象型引数で隠れた能力 constraint の拒否</summary>
    [Test]
    public async Task Declaration_violations_reject_member_type_constraints()
    {
        using var probe = new PurePolicySourceProbe(
            Assembly,
            PurePolicyConstructedContainingProbeSources.ConstrainedMemberSurface
        );
        var ledger = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [
                $"{Assembly}::Parameter::Probe.Application.Consumer::Use`0("
                    + "value:global::Probe.Domain.IPolicy)::policy"
            ] = "member 型の original constraint に能力型を隠す方針",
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
}
