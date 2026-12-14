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

/// <summary>生成 member 名の決定規則</summary>
public sealed class EffectEnvironmentGeneratorNamingTests
{
    /// <summary>生成 member の役割に応じた identifier 変換規則</summary>
    [Test]
    public async Task Constructor_parameters_are_camel_case_and_keyword_safe_while_properties_stay_pascal_case()
    {
        var result = RunGenerator(
            """
            using EffectSystem.Domain;

            namespace Probe;

            internal sealed class Clock;
            internal sealed class Class;

            internal interface IRequireClock : IEffectRequirements
            {
                Clock Clock { get; }
            }

            internal interface IRequireClass : IEffectRequirements
            {
                Class Class { get; }
            }

            [EffectEnvironment]
            internal sealed partial record Environment : IRequireClock, IRequireClass;
            """
        );

        var generated = GeneratedEnvironmentSource(result);
        await Assert
            .That(generated)
            .Contains("public Environment(global::Probe.Clock clock, global::Probe.Class @class)");
        await Assert.That(generated).Contains("/// <param name=\"clock\">");
        await Assert.That(generated).Contains("/// <param name=\"class\">");
        await Assert.That(generated).Contains("this.Clock = clock;");
        await Assert.That(generated).Contains("this.Class = @class;");
        await Assert.That(generated).Contains("public global::Probe.Clock Clock { get; }");
        await Assert.That(generated).Contains("public global::Probe.Class Class { get; }");
        await Assert.That(CompilationErrors(result.Compilation)).IsEmpty();
    }

    /// <summary>camelCase 衝突 parameter の決定的 suffix</summary>
    [Test]
    public async Task Colliding_camel_case_parameter_names_receive_deterministic_suffixes()
    {
        var result = RunGenerator(
            """
            using EffectSystem.Domain;

            namespace Probe;

            internal interface IUpperClock;
            internal interface IClockTwo;
            internal interface ILowerClock;

            internal interface IRequireClocks : IEffectRequirements
            {
                IUpperClock Clock { get; }
                IClockTwo Clock2 { get; }
                ILowerClock clock { get; }
            }

            [EffectEnvironment]
            internal sealed partial record Environment : IRequireClocks;
            """
        );

        var generated = GeneratedEnvironmentSource(result);
        await Assert
            .That(generated)
            .Contains(
                "public Environment(global::Probe.IUpperClock clock, global::Probe.IClockTwo clock2, global::Probe.ILowerClock clock3)"
            );
        await Assert.That(generated).Contains("this.Clock = clock;");
        await Assert.That(generated).Contains("this.Clock2 = clock2;");
        await Assert.That(generated).Contains("this.clock = clock3;");
        await Assert.That(CompilationErrors(result.Compilation)).IsEmpty();
    }
}
