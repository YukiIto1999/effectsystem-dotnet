using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys013;

/// <summary>delegate 呼出し範囲の境界検証</summary>
public sealed class Effsys013InvocationScopeTests
{
    /// <summary>effect-shaped delegate 呼出しに対する診断適用範囲</summary>
    [Test]
    public async Task Effsys013_matches_effsys011_scope_exclusions()
    {
        const string definitionSource = """
            using System;

            namespace EffectSystem.Domain;

            internal static class Invocations
            {
                internal static void Invoke(Action action) => action();
            }
            """;
        const string testSource = """
            using System;

            namespace Probe.Application;

            internal static class Invocations
            {
                internal static void Invoke(Action action) => action();
            }
            """;
        const string adapterSource = """
            using System;

            namespace Probe.Infrastructure.Domain
            {
                internal static class Adapter
                {
                    internal static void Invoke(Action action) => action();
                }
            }

            namespace Probe.Composition.Application
            {
                internal static class Wiring
                {
                    internal static void Invoke(Action action) => action();
                }
            }
            """;
        const string spoofedDefinitionSource = """
            using System;

            namespace EffectSystem.Domain;

            internal static class Invocations
            {
                internal static void Invoke(Action action) => action();
            }
            """;

        var definitionDiagnostics = await RunAnalyzerWithEffectSystemReference(
            "EffectSystem",
            definitionSource
        );
        var testDiagnostics = await RunAnalyzerWithEffectSystemReference("Probe.Tests", testSource);
        var adapterDiagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Consumer",
            adapterSource
        );
        var spoofedDiagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Consumer",
            spoofedDefinitionSource
        );

        await Assert
            .That(definitionDiagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS013"))
            .IsEqualTo(0);
        await Assert
            .That(testDiagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS013"))
            .IsEqualTo(0);
        await Assert
            .That(adapterDiagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS013"))
            .IsEqualTo(0);
        await Assert
            .That(spoofedDiagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS013"))
            .IsEqualTo(1);
    }
}
