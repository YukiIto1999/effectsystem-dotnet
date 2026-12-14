using EffectSystem.Testing.Reflection;
using EffectSystem.Testing.Tests.Scanning;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Reflection.CurrentReceivers;

/// <summary>現行受信型終端規則の適合判定</summary>
public sealed class ReflectionTerminationConformanceTests
{
    /// <summary>現行 receiver family の全 public overload 発火</summary>
    [Test]
    public async Task Receiver_type_rules_cover_every_current_public_overload()
    {
        var (source, expectedCounts) =
            ReflectionTerminationProbeSources.CurrentReceiverFamilyMethodGroups();
        using var probe = new TerminationProbe(source, "CurrentReceiverFamily.cs");

        var violations = ReflectionTerminationConformance.Violations(probe.Scan);
        var actualCounts = TerminationProbe
            .Primitives(violations)
            .GroupBy(api => api, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

        await Assert.That(expectedCounts.Values.All(count => count > 0)).IsTrue();
        await Assert.That(actualCounts.Count).IsEqualTo(expectedCounts.Count);
        foreach (var (api, expectedCount) in expectedCounts)
            await Assert.That(actualCounts.GetValueOrDefault(api)).IsEqualTo(expectedCount);
    }
}
