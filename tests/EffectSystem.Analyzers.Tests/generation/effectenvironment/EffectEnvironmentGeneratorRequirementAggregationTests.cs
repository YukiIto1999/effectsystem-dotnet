using System.Collections.Immutable;
using System.Reflection;
using EffectSystem.Analyzers.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Generation.EffectEnvironment.EffectEnvironmentGeneratorTestHarness;

namespace EffectSystem.Analyzers.Tests.Generation.EffectEnvironment;

/// <summary>要求能力 property 集約の検証</summary>
public sealed class EffectEnvironmentGeneratorRequirementAggregationTests
{
    /// <summary>追加要求 interface に対応する environment member 生成</summary>
    [Test]
    public async Task Adding_a_requirement_interface_adds_its_constructor_argument_and_property()
    {
        const string declarations = """
            using EffectSystem.Domain;

            namespace Probe;

            internal interface IClock;
            internal interface IIdMint;

            internal interface IRequireClock : IEffectRequirements
            {
                IClock Clock { get; }
            }

            internal interface IRequireIdMint : IEffectRequirements
            {
                IIdMint IdMint { get; }
            }
            """;
        var single = RunGenerator(
            declarations
                + """

                [EffectEnvironment]
                internal sealed partial record Environment : IRequireClock;
                """
        );
        var combined = RunGenerator(
            declarations
                + """

                [EffectEnvironment]
                internal sealed partial record Environment : IRequireClock, IRequireIdMint;
                """
        );

        await Assert.That(GeneratedEnvironmentSource(single)).DoesNotContain("IdMint");
        await Assert
            .That(GeneratedEnvironmentSource(combined))
            .Contains("global::Probe.IIdMint idMint");
        await Assert.That(CompilationErrors(combined.Compilation)).IsEmpty();
    }

    /// <summary>継承要求 property の決定順による集約</summary>
    [Test]
    public async Task Inherited_requirement_properties_are_aggregated_in_deterministic_order()
    {
        var result = RunGenerator(
            """
            using EffectSystem.Domain;

            namespace Probe;

            internal interface IDerived;
            internal interface IBase;

            internal interface IRequireBase : IEffectRequirements
            {
                IBase Base { get; }
            }

            internal interface IRequireDerived : IRequireBase
            {
                IDerived Derived { get; }
            }

            [EffectEnvironment]
            internal sealed partial record Environment : IRequireDerived;
            """
        );

        var generated = GeneratedEnvironmentSource(result);
        await Assert.That(result.GeneratorDiagnostics).IsEmpty();
        await Assert.That(generated).Contains("global::Probe.IDerived derived");
        await Assert.That(generated).Contains("global::Probe.IBase @base");
        await Assert
            .That(generated.IndexOf("global::Probe.IDerived derived", StringComparison.Ordinal))
            .IsLessThan(generated.IndexOf("global::Probe.IBase @base", StringComparison.Ordinal));
        await Assert.That(CompilationErrors(result.Compilation)).IsEmpty();
    }
}
