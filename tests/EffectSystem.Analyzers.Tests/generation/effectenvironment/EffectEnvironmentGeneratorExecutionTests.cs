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

/// <summary>生成環境による効果実行の検証</summary>
public sealed class EffectEnvironmentGeneratorExecutionTests
{
    /// <summary>生成済み nested 環境による単一能力 Effect の実行</summary>
    [Test]
    public async Task Generated_nested_single_capability_environment_runs_the_effect()
    {
        var result = RunGenerator(
            """
            using EffectSystem.Domain;

            namespace Probe;

            internal interface IPort
            {
                int Read();
            }

            internal interface IRequirePort : IEffectRequirements
            {
                IPort Port { get; }
            }

            public partial class Root
            {
                [EffectEnvironment]
                private sealed partial record Environment : IRequirePort;

                public static int Run()
                {
                    var environment = new Environment(new Port());
                    var computation = new Effect<Environment, int>(requirements => requirements.Port.Read());
                    return new EffectRuntime<Environment>(environment).Run(computation, System.Threading.CancellationToken.None);
                }

                private sealed class Port : IPort
                {
                    public int Read() => 42;
                }
            }
            """
        );

        await Assert.That(result.GeneratorDiagnostics).IsEmpty();
        await Assert.That(CompilationErrors(result.Compilation)).IsEmpty();
        await Assert.That(Execute(result.Compilation, "Probe.Root", "Run")).IsEqualTo(42);
    }

    /// <summary>base list 優先で確定する生成 constructor の parameter 順</summary>
    [Test]
    public async Task Generated_constructor_follows_base_list_then_property_declaration_order()
    {
        var result = RunGenerator(
            """
            using EffectSystem.Domain;

            namespace Probe;

            internal interface IThird
            {
                int Value { get; }
            }

            internal interface IFirst
            {
                int Value { get; }
            }

            internal interface ISecond
            {
                int Value { get; }
            }

            internal interface IRequirePair : IEffectRequirements
            {
                IFirst First { get; }
                ISecond Second { get; }
            }

            internal interface IRequireThird : IEffectRequirements
            {
                IThird Third { get; }
            }

            public partial class Root
            {
                [EffectEnvironment]
                private sealed partial record Environment : IRequireThird, IRequirePair;

                public static int Run()
                {
                    var environment = new Environment(new Third(3), new First(1), new Second(2));
                    var computation = new Effect<Environment, int>(requirements =>
                        requirements.Third.Value * 100 + requirements.First.Value * 10 + requirements.Second.Value);
                    return new EffectRuntime<Environment>(environment).Run(computation, System.Threading.CancellationToken.None);
                }

                private sealed record Third(int Value) : IThird;
                private sealed record First(int Value) : IFirst;
                private sealed record Second(int Value) : ISecond;
            }
            """
        );

        var generated = GeneratedEnvironmentSource(result);
        await Assert.That(result.GeneratorDiagnostics).IsEmpty();
        await Assert
            .That(generated.IndexOf("global::Probe.IThird third", StringComparison.Ordinal))
            .IsLessThan(generated.IndexOf("global::Probe.IFirst first", StringComparison.Ordinal));
        await Assert
            .That(generated.IndexOf("global::Probe.IFirst first", StringComparison.Ordinal))
            .IsLessThan(
                generated.IndexOf("global::Probe.ISecond second", StringComparison.Ordinal)
            );
        await Assert.That(CompilationErrors(result.Compilation)).IsEmpty();
        await Assert.That(Execute(result.Compilation, "Probe.Root", "Run")).IsEqualTo(312);
    }
}
