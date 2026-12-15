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

/// <summary>環境宣言形による生成結果の検証</summary>
public sealed class EffectEnvironmentGeneratorDeclarationShapeTests
{
    /// <summary>record struct 環境に対するコンパイル可能な partial 生成</summary>
    [Test]
    public async Task Record_struct_environment_generates_valid_partial_code()
    {
        var result = RunGenerator(
            """
            using EffectSystem.Domain;

            namespace Probe;

            internal interface IPort;
            internal interface IRequirePort : IEffectRequirements
            {
                IPort Port { get; }
            }

            [EffectEnvironment]
            internal readonly partial record struct Environment : IRequirePort;
            """
        );

        await Assert.That(result.GeneratorDiagnostics).IsEmpty();
        await Assert
            .That(GeneratedEnvironmentSource(result))
            .DoesNotContain("sealed partial record struct");
        await Assert.That(CompilationErrors(result.Compilation)).IsEmpty();
    }

    /// <summary>別 partial 宣言にある要求 base list の集約</summary>
    [Test]
    public async Task Requirement_base_list_can_be_declared_in_another_partial_part()
    {
        var result = RunGenerator(
            """
            using EffectSystem.Domain;

            namespace Probe;

            internal interface IPort;
            internal interface IRequirePort : IEffectRequirements
            {
                IPort Port { get; }
            }

            [EffectEnvironment]
            internal sealed partial record Environment;

            internal sealed partial record Environment : IRequirePort;
            """
        );

        await Assert.That(result.GeneratorDiagnostics).IsEmpty();
        await Assert.That(GeneratedEnvironmentSource(result)).Contains("global::Probe.IPort port");
        await Assert.That(CompilationErrors(result.Compilation)).IsEmpty();
    }

    /// <summary>全 containing type が partial の場合の nested 環境生成</summary>
    [Test]
    public async Task All_partial_containing_types_generate_nested_environment()
    {
        var result = RunGenerator(
            """
            using EffectSystem.Domain;

            namespace Probe;

            internal interface IPort;
            internal interface IRequirePort : IEffectRequirements
            {
                IPort Port { get; }
            }

            internal static partial class Outer
            {
                internal static partial class Middle
                {
                    [EffectEnvironment]
                    internal sealed partial record Environment : IRequirePort;
                }
            }
            """
        );

        await Assert.That(result.GeneratorDiagnostics).IsEmpty();
        await Assert.That(GeneratedEnvironmentSource(result)).Contains("partial class Middle");
        await Assert.That(CompilationErrors(result.Compilation)).IsEmpty();
    }
}
