using EffectSystem.Testing.Policies;
using EffectSystem.Testing.Scanning;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Policies;

/// <summary>純粋方針台帳 key の assembly identity 境界</summary>
public sealed class PurePolicyAssemblyIdentityConformanceTests
{
    /// <summary>同じ metadata 宣言の異なる assembly identity での区別</summary>
    [Test]
    public async Task Declaration_keys_distinguish_assembly_identities()
    {
        using var first = new PurePolicySourceProbe(
            "Probe.Policy.First",
            PurePolicySourceProbeSources.PolicySeams
        );
        using var second = new PurePolicySourceProbe(
            "Probe.Policy.Second",
            PurePolicySourceProbeSources.PolicySeams
        );

        var firstKeys = DeclarationKeys(first.Scan);
        var secondKeys = DeclarationKeys(second.Scan);

        await Assert
            .That(
                firstKeys.All(key =>
                    key.StartsWith("Probe.Policy.First::", StringComparison.Ordinal)
                )
            )
            .IsTrue();
        await Assert
            .That(
                secondKeys.All(key =>
                    key.StartsWith("Probe.Policy.Second::", StringComparison.Ordinal)
                )
            )
            .IsTrue();
        await Assert.That(firstKeys.Intersect(secondKeys, StringComparer.Ordinal)).IsEmpty();
        await Assert
            .That(firstKeys.Select(WithoutAssembly))
            .IsEquivalentTo(secondKeys.Select(WithoutAssembly));
    }

    private static string[] DeclarationKeys(PureCoreSourceScan scan) =>
        PurePolicyDeclarationScanner
            .Scan(PureCoreSourceCompilation.Create(scan), scan)
            .Select(fact => fact.Key)
            .ToArray();

    private static string WithoutAssembly(string key) =>
        key[(key.IndexOf("::", StringComparison.Ordinal) + 2)..];
}
