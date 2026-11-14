using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics;

/// <summary>実行境界外の効果実行診断</summary>
public sealed class Effsys002RuntimeBoundaryTests
{
    /// <summary>EffectRuntime.Run に対する EFFSYS002 の layer 境界</summary>
    [Test]
    public async Task Effsys002_detects_runtime_execution_in_libs_layers_only()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Domain
            {
                internal static class DomainExecution
                {
                    internal static void Run(EffectRuntime<NoRequirements> runtime, Effect<NoRequirements, string, int> effect) =>
                        _ = runtime.Run(effect, default, _ => "deadline", default);

                    internal static System.Threading.Tasks.ValueTask<EffectExit<string, int>> RunDirect(
                        Effect<NoRequirements, string, int> effect) =>
                        effect.Run(new NoRequirements(), default, default);
                }
            }

            namespace Probe.Infrastructure
            {
                internal static class InfrastructureExecution
                {
                    internal static void Run(EffectRuntime<NoRequirements> runtime, Effect<NoRequirements, string, int> effect) =>
                        _ = runtime.Run(effect, default, _ => "deadline", default);

                    internal static System.Threading.Tasks.ValueTask<EffectExit<string, int>> RunDirect(
                        Effect<NoRequirements, string, int> effect) =>
                        effect.Run(new NoRequirements(), default, default);
                }
            }

            namespace Probe.Composition
            {
                internal static class BoundaryExecution
                {
                    internal static void Run(EffectRuntime<NoRequirements> runtime, Effect<NoRequirements, string, int> effect) =>
                        _ = runtime.Run(effect, default, _ => "deadline", default);

                    internal static System.Threading.Tasks.ValueTask<EffectExit<string, int>> RunDirect(
                        Effect<NoRequirements, string, int> effect) =>
                        effect.Run(new NoRequirements(), default, default);
                }
            }

            namespace EffectSystem.Domain
            {
                internal static class DefinitionExecution
                {
                    internal static System.Threading.Tasks.ValueTask<EffectExit<string, int>> RunDirect(
                        Effect<NoRequirements, string, int> effect) =>
                        effect.Run(new NoRequirements(), default, default);
                }
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS002", "EFFSYS002", "EFFSYS002", "EFFSYS002");
    }
}
