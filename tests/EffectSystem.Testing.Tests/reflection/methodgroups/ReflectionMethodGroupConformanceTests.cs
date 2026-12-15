using EffectSystem.Testing.Reflection;
using EffectSystem.Testing.Tests.Scanning;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Reflection.MethodGroups;

/// <summary>reflection メソッドグループ終端規則の適合判定</summary>
public sealed class ReflectionTerminationConformanceTests
{
    /// <summary>runtime reflection method group の全発火</summary>
    [Test]
    public async Task Runtime_reflection_method_groups_are_rejected()
    {
        using var probe = new TerminationProbe(
            ReflectionTerminationProbeSources.MethodGroups,
            "RuntimeReflectionMethodGroups.cs"
        );

        var violations = ReflectionTerminationConformance.Violations(probe.Scan);
        var apis = TerminationProbe
            .Primitives(violations)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var invokerOverloadCounts = TerminationProbe
            .Primitives(violations)
            .Where(api =>
                api
                    is "System.Reflection.MethodInvoker.Invoke"
                        or "System.Reflection.ConstructorInvoker.Invoke"
            )
            .GroupBy(api => api, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

        await Assert
            .That(invokerOverloadCounts.GetValueOrDefault("System.Reflection.MethodInvoker.Invoke"))
            .IsEqualTo(6);
        await Assert
            .That(
                invokerOverloadCounts.GetValueOrDefault(
                    "System.Reflection.ConstructorInvoker.Invoke"
                )
            )
            .IsEqualTo(6);
        await Assert
            .That(
                apis.SequenceEqual([
                    "System.Activator.CreateInstance",
                    "System.Activator.CreateInstanceFrom",
                    "System.ComponentModel.TypeDescriptor.CreateInstance",
                    "System.Delegate.DynamicInvoke",
                    "System.Reflection.ConstructorInfo.Invoke",
                    "System.Reflection.ConstructorInvoker.Invoke",
                    "System.Reflection.Emit.DynamicMethod.Invoke",
                    "System.Reflection.EventInfo.AddEventHandler",
                    "System.Reflection.EventInfo.RemoveEventHandler",
                    "System.Reflection.FieldInfo.GetValue",
                    "System.Reflection.FieldInfo.GetValueDirect",
                    "System.Reflection.FieldInfo.SetValue",
                    "System.Reflection.FieldInfo.SetValueDirect",
                    "System.Reflection.IReflect.InvokeMember",
                    "System.Reflection.MethodBase.Invoke",
                    "System.Reflection.MethodInvoker.Invoke",
                    "System.Reflection.PropertyInfo.GetValue",
                    "System.Reflection.PropertyInfo.SetValue",
                    "System.Reflection.TypeDelegator.InvokeMember",
                    "System.Type.InvokeMember",
                ])
            )
            .IsTrue();
    }
}
