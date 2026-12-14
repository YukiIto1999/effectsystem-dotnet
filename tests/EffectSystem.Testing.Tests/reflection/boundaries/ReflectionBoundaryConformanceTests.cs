using EffectSystem.Testing.Reflection;
using EffectSystem.Testing.Tests.Scanning;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Reflection.Boundaries;

/// <summary>reflection 境界終端規則の適合判定</summary>
public sealed class ReflectionTerminationConformanceTests
{
    /// <summary>reflection producer の非発火</summary>
    [Test]
    public async Task Delegate_pointer_and_metadata_factories_are_allowed()
    {
        using var probe = new TerminationProbe(
            ReflectionTerminationProbeSources.Factories,
            "ReflectionFactories.cs"
        );

        var violations = ReflectionTerminationConformance.Violations(probe.Scan);

        await Assert.That(violations).IsEmpty();
    }

    /// <summary>escaped nameof 内の reflection method group 発火</summary>
    [Test]
    public async Task Escaped_nameof_does_not_hide_reflection_method_groups()
    {
        using var probe = new TerminationProbe(
            ReflectionTerminationProbeSources.EscapedNameOf,
            "EscapedNameof.cs"
        );

        var apis = TerminationProbe.Primitives(
            ReflectionTerminationConformance.Violations(probe.Scan)
        );

        await Assert.That(apis.Count).IsEqualTo(1);
        await Assert.That(apis[0]).IsEqualTo("System.Reflection.MethodBase.Invoke");
    }
}
