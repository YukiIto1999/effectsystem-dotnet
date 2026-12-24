using EffectSystem.Testing.Reflection;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Scanning;

/// <summary>TypeModeling の生成 member を参照する source の走査</summary>
public sealed class PureCoreSourceGeneratedMemberTests
{
    /// <summary>生成された構築子と値を使う値オブジェクトの source を走査し、手書きの違反だけを報告すること</summary>
    [Test]
    public async Task Value_object_source_is_scanned_with_its_generated_members()
    {
        using var probe = new TerminationProbe(
            """
            using System;
            using TypeModeling.Domain;

            namespace Probe.Domain;

            [ValueObject, Comparable]
            public sealed partial class Quantity
            {
                public static Result<Quantity, string> Parse(int raw) =>
                    raw < 0 ? Result.Failed("negative") : Result.Succeeded(new Quantity(raw));

                public bool IsAtLeast(Quantity other) => this >= other && Value >= other.Value;

                public static object? Reflective(Type type) => Activator.CreateInstance(type);
            }
            """,
            "Quantity.cs"
        );

        var violations = ReflectionTerminationConformance.Violations(probe.Scan);

        await Assert
            .That(TerminationProbe.Primitives(violations))
            .IsEquivalentTo(["System.Activator.CreateInstance"]);
    }
}
