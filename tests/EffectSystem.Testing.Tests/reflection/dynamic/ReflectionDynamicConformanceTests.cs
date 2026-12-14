using EffectSystem.Testing.Reflection;
using EffectSystem.Testing.Tests.Scanning;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Reflection.Dynamic;

/// <summary>動的束縛終端規則の適合判定</summary>
public sealed class ReflectionTerminationConformanceTests
{
    /// <summary>dynamic invocation の発火</summary>
    [Test]
    public async Task Dynamic_invocation_is_rejected()
    {
        using var probe = new TerminationProbe(
            ReflectionTerminationProbeSources.DynamicInvocation,
            "DynamicInvocation.cs"
        );

        var apis = TerminationProbe.Primitives(
            ReflectionTerminationConformance.Violations(probe.Scan)
        );

        await Assert.That(apis.Count).IsEqualTo(1);
        await Assert.That(apis[0]).IsEqualTo("CSharp.dynamic invocation");
    }

    /// <summary>dynamic runtime binding の 8 operation 発火</summary>
    [Test]
    public async Task Dynamic_runtime_binding_operations_are_rejected()
    {
        using var probe = new TerminationProbe(
            ReflectionTerminationProbeSources.DynamicOperations,
            "DynamicOperations.cs"
        );

        var apis = TerminationProbe
            .Primitives(ReflectionTerminationConformance.Violations(probe.Scan))
            .Order(StringComparer.Ordinal)
            .ToArray();

        await Assert
            .That(
                apis.SequenceEqual([
                    "CSharp.dynamic binary operation",
                    "CSharp.dynamic compound assignment",
                    "CSharp.dynamic conversion",
                    "CSharp.dynamic increment or decrement",
                    "CSharp.dynamic indexer access",
                    "CSharp.dynamic member reference",
                    "CSharp.dynamic object creation",
                    "CSharp.dynamic unary operation",
                ])
            )
            .IsTrue();
    }
}
