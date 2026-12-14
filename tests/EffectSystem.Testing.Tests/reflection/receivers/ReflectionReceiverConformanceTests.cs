using EffectSystem.Testing.Reflection;
using EffectSystem.Testing.Tests.Scanning;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Reflection.Receivers;

/// <summary>reflection 受信型終端規則の適合判定</summary>
public sealed class ReflectionTerminationConformanceTests
{
    /// <summary>Type 派生 receiver の invoke family 発火</summary>
    [Test]
    public async Task Derived_receiver_invoke_family_members_are_rejected()
    {
        using var probe = new TerminationProbe(
            ReflectionTerminationProbeSources.DerivedReceiver,
            "DerivedReceiver.cs"
        );

        var apis = TerminationProbe
            .Primitives(ReflectionTerminationConformance.Violations(probe.Scan))
            .Order(StringComparer.Ordinal)
            .ToArray();

        await Assert
            .That(
                apis.SequenceEqual([
                    "Probe.Application.FutureType.InvokeMember",
                    "Probe.Application.FutureType.InvokeMember",
                    "System.ComponentModel.TypeDescriptor.CreateInstance",
                ])
            )
            .IsTrue();
    }

    /// <summary>IReflect 直接実装 receiver の invoke family 発火</summary>
    [Test]
    public async Task Interface_receiver_invoke_family_members_are_rejected()
    {
        using var probe = new TerminationProbe(
            ReflectionTerminationProbeSources.InterfaceReceiver,
            "InterfaceReceiver.cs"
        );

        var apis = TerminationProbe.Primitives(
            ReflectionTerminationConformance.Violations(probe.Scan)
        );

        await Assert.That(apis.Count).IsEqualTo(2);
        await Assert
            .That(
                apis.All(api => api == "Probe.Application.DirectReflectImplementation.InvokeMember")
            )
            .IsTrue();
    }

    /// <summary>Type 制約 receiver の invoke family 発火</summary>
    [Test]
    public async Task Constrained_receiver_invoke_family_members_are_rejected()
    {
        using var probe = new TerminationProbe(
            ReflectionTerminationProbeSources.ConstrainedReceiver,
            "ConstrainedReceiver.cs"
        );

        var apis = TerminationProbe.Primitives(
            ReflectionTerminationConformance.Violations(probe.Scan)
        );

        await Assert.That(apis.Count).IsEqualTo(2);
        await Assert.That(apis.All(api => api == "System.Type.InvokeMember")).IsTrue();
    }
}
