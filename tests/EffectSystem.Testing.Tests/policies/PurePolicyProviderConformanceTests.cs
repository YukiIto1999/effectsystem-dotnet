using EffectSystem.Testing.Policies;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Policies;

/// <summary>具象 comparer provider の理由付き台帳適合判定</summary>
public sealed class PurePolicyProviderConformanceTests
{
    private const string Assembly = "EffectSystem.Testing.PurePolicyProviderProbe";

    /// <summary>具象 comparer の型宣言と局所束縛を宣言台帳へ載せること</summary>
    [Test]
    public async Task Declaration_violations_inventory_concrete_comparer_providers()
    {
        using var probe = new PurePolicySourceProbe(Assembly, PurePolicyProviderProbeSources.Seams);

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
        await Assert
            .That(
                violations.Any(violation =>
                    violation.Contains("::current", StringComparison.Ordinal)
                )
            )
            .IsTrue();
        await Assert
            .That(
                violations.Any(violation =>
                    violation.Contains("Probe.Domain::OrdinalComparer", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }

    /// <summary>BCL factory と純粋核外 constructor を利用面台帳へ載せること</summary>
    [Test]
    public async Task Use_site_violations_inventory_concrete_comparer_providers()
    {
        using var probe = new PurePolicySourceProbe(Assembly, PurePolicyProviderProbeSources.Seams);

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
            .IsEqualTo(2);
        await Assert
            .That(
                violations.Any(violation =>
                    violation.Contains("::Default", StringComparison.Ordinal)
                )
            )
            .IsTrue();
        await Assert
            .That(
                violations.Any(violation =>
                    violation.Contains(
                        "Probe.Infrastructure::CurrentCultureComparer",
                        StringComparison.Ordinal
                    )
                )
            )
            .IsTrue();
    }

    /// <summary>comparable 値を comparer provider として数えないこと</summary>
    [Test]
    public async Task Source_violations_allow_comparable_values()
    {
        using var probe = new PurePolicySourceProbe(
            Assembly,
            PurePolicyProviderProbeSources.ValuesOnly
        );

        var violations = PurePolicyConformance
            .DeclarationViolations(
                probe.Scan,
                new Dictionary<string, string>(StringComparer.Ordinal)
            )
            .Concat(
                PurePolicyConformance.UseSiteViolations(
                    probe.Scan,
                    new Dictionary<string, string>(StringComparer.Ordinal)
                )
            );

        await Assert.That(violations).IsEmpty();
    }

    /// <summary>source spoof を正規 comparer provider として数えないこと</summary>
    [Test]
    public async Task Source_violations_reject_framework_comparer_spoofing()
    {
        using var probe = new PurePolicySourceProbe(Assembly, PurePolicyProviderProbeSources.Spoof);

        var violations = PurePolicyConformance
            .DeclarationViolations(
                probe.Scan,
                new Dictionary<string, string>(StringComparer.Ordinal)
            )
            .Concat(
                PurePolicyConformance.UseSiteViolations(
                    probe.Scan,
                    new Dictionary<string, string>(StringComparer.Ordinal)
                )
            );

        await Assert.That(violations).IsEmpty();
    }
}
