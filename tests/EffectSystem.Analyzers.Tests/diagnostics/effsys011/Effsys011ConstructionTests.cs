using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys011;

/// <summary>run delegate による Effect 構築診断</summary>
public sealed class Effsys011ConstructionTests
{
    /// <summary>純粋核の run delegate 指定 Effect 構築に限定した EFFSYS011 発火</summary>
    [Test]
    public async Task Effsys011_prohibits_effect_run_delegate_construction_only_in_pure_layers()
    {
        var diagnostics = await RunAnalyzer(
            """
            using System.Threading.Tasks;
            using EffectSystem.Domain;

            namespace Probe.Application
            {
                internal static class Authoring
                {
                    internal static Effect<NoRequirements, string, int> Build() =>
                        new Effect<NoRequirements, string, int>((_, _, _) =>
                            new ValueTask<EffectExit<string, int>>(new EffectExit<string, int>.Succeeded(1)));
                }
            }

            namespace Probe.Infrastructure
            {
                internal static class Adapter
                {
                    internal static Effect<NoRequirements, string, int> Build() =>
                        new Effect<NoRequirements, string, int>((_, _, _) =>
                            new ValueTask<EffectExit<string, int>>(new EffectExit<string, int>.Succeeded(1)));
                }
            }

            namespace Probe.Composition
            {
                internal static class Wiring
                {
                    internal static Effect<NoRequirements, string, int> Build() =>
                        new Effect<NoRequirements, string, int>((_, _, _) =>
                            new ValueTask<EffectExit<string, int>>(new EffectExit<string, int>.Succeeded(1)));
                }
            }

            namespace EffectSystem.Domain
            {
                internal static class DefinitionAuthoring
                {
                    internal static Effect<NoRequirements, string, int> Build() =>
                        new Effect<NoRequirements, string, int>((_, _, _) =>
                            new ValueTask<EffectExit<string, int>>(new EffectExit<string, int>.Succeeded(1)));
                }
            }
            """
        );

        var diagnostic = diagnostics.Single(candidate => candidate.Id == "EFFSYS011");
        var source = await DiagnosticSourceAsync(diagnostic, CancellationToken.None);
        await Assert.That(source).StartsWith("new Effect<NoRequirements, string, int>");
    }

    /// <summary>テストアセンブリ内の run delegate 構築に対する診断の非発火</summary>
    [Test]
    public async Task Effsys011_allows_effect_run_delegate_construction_in_test_assemblies()
    {
        var testDiagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Tests",
            """
            using System.Threading.Tasks;
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal static class TestAuthoring
            {
                internal static Effect<NoRequirements, string, int> Build() =>
                    new Effect<NoRequirements, string, int>((_, _, _) =>
                        new ValueTask<EffectExit<string, int>>(new EffectExit<string, int>.Succeeded(1)));
            }
            """
        );
        await Assert
            .That(testDiagnostics.Count(candidate => candidate.Id == "EFFSYS011"))
            .IsEqualTo(0);
    }
}
