using EffectSystem.Testing.Policies;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Policies;

/// <summary>delegate の by-reference 面に対する分類整合</summary>
public sealed class PurePolicyDelegateSurfaceConformanceTests
{
    private static readonly string[] PolicyNames =
    [
        "Probe.Domain.IRefReturnPolicy",
        "Probe.Domain.IRefReadonlyReturnPolicy",
        "Probe.Domain.IRefParameterPolicy",
        "Probe.Domain.IInParameterPolicy",
        "Probe.Domain.IOutParameterPolicy",
    ];

    /// <summary>source と reflection の双方での by-reference delegate の拒否</summary>
    [Test]
    public async Task Source_and_reflection_reject_all_by_reference_delegate_surfaces()
    {
        using var probe = new PurePolicyDelegateSurfaceProbe();
        var sourceFacts = new SourcePurePolicyFacts(probe.Compilation);
        var reflectionFacts = new ReflectionPurePolicyFacts(
            new HashSet<System.Reflection.Assembly> { probe.Assembly }
        );

        var sourceAccepted = PolicyNames
            .Where(name =>
                sourceFacts.ContainsPurePolicy(
                    probe.Compilation.GetTypeByMetadataName(name)
                        ?? throw new InvalidOperationException($"{name} の symbol がない")
                )
            )
            .ToArray();
        var reflectionAccepted = PolicyNames
            .Where(name =>
                reflectionFacts.IsPurePolicy(
                    probe.Assembly.GetType(name)
                        ?? throw new InvalidOperationException($"{name} の型がない")
                )
            )
            .ToArray();

        await Assert.That(sourceAccepted).IsEmpty();
        await Assert.That(reflectionAccepted).IsEmpty();
    }
}
