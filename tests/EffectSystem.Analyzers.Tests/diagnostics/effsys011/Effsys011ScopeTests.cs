using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys011;

/// <summary>raw thunk 著述範囲の境界検証</summary>
public sealed class Effsys011ScopeTests
{
    /// <summary>定義 assembly 内 domain namespace に対する EFFSYS011 非発火</summary>
    [Test]
    public async Task Effsys011_excludes_the_effectsystem_domain_namespace_within_the_definition_assembly_and_test_projects()
    {
        const string definitionSource = """
            using EffectSystem.Domain;

            namespace EffectSystem.Domain;

            internal static class Authoring
            {
                internal static Effect<NoRequirements, string, int> Sync() =>
                    new EffectContext<NoRequirements, string>().Sync(() => 1);

                internal static System.Func<System.Func<int>, Effect<NoRequirements, string, int>> Capture() =>
                    new EffectContext<NoRequirements, string>().Sync;
            }
            """;
        const string testSource = """
            using EffectSystem.Domain;

            namespace Probe.Domain;

            internal static class Authoring
            {
                internal static Effect<NoRequirements, string, int> Sync() =>
                    new EffectContext<NoRequirements, string>().Sync(() => 1);

                internal static System.Func<System.Func<int>, Effect<NoRequirements, string, int>> Capture() =>
                    new EffectContext<NoRequirements, string>().Sync;
            }
            """;

        var definitionDiagnostics = await RunAnalyzerWithEffectSystemReference(
            "EffectSystem",
            definitionSource
        );
        var testDiagnostics = await RunAnalyzerWithEffectSystemReference("Probe.Tests", testSource);

        await Assert
            .That(definitionDiagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS011"))
            .IsEqualTo(0);
        await Assert
            .That(testDiagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS011"))
            .IsEqualTo(0);
    }

    /// <summary>assembly identity に基づく EFFSYS011 適用境界</summary>
    [Test]
    public async Task Effsys011_requires_the_definition_assembly_and_excludes_adapter_namespace_segments()
    {
        const string spoofedDefinitionNamespace = """
            using EffectSystem.Domain;

            namespace EffectSystem.Domain;

            internal static class SpoofedAuthoring
            {
                internal static Effect<NoRequirements, string, int> Sync() =>
                    new EffectContext<NoRequirements, string>().Sync(() => 1);

                internal static System.Func<System.Func<int>, Effect<NoRequirements, string, int>> Capture() =>
                    new EffectContext<NoRequirements, string>().Sync;
            }
            """;
        const string adapterNamespaces = """
            using EffectSystem.Domain;

            namespace Probe.Infrastructure.Domain
            {
                internal static class Adapter
                {
                    internal static Effect<NoRequirements, string, int> Sync() =>
                        new EffectContext<NoRequirements, string>().Sync(() => 1);

                    internal static System.Func<System.Func<int>, Effect<NoRequirements, string, int>> Capture() =>
                        new EffectContext<NoRequirements, string>().Sync;
                }
            }

            namespace Probe.Composition.Application
            {
                internal static class Wiring
                {
                    internal static Effect<NoRequirements, string, int> Sync() =>
                        new EffectContext<NoRequirements, string>().Sync(() => 1);

                    internal static System.Func<System.Func<int>, Effect<NoRequirements, string, int>> Capture() =>
                        new EffectContext<NoRequirements, string>().Sync;
                }
            }
            """;

        var spoofedDiagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Consumer",
            spoofedDefinitionNamespace
        );
        var adapterDiagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Consumer",
            adapterNamespaces
        );

        await Assert
            .That(spoofedDiagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS011"))
            .IsEqualTo(2);
        await Assert
            .That(adapterDiagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS011"))
            .IsEqualTo(0);
    }
}
