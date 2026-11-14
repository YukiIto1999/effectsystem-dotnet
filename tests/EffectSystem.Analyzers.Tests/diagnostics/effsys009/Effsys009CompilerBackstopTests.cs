using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys009;

/// <summary>CLR 型同一性による compiler backstop</summary>
public sealed class Effsys009CompilerBackstopTests
{
    /// <summary>異なる要求型への boxed Effect cast に対する compiler 拒否</summary>
    [Test]
    public async Task Csharp_rejects_cross_requirements_execution_while_effect_is_boxed()
    {
        var result = await RunAnalyzerAllowingCompilerErrors(
            """
            using EffectSystem.Domain;

            namespace Probe.Composition;

            internal sealed class RequirementsOne : IEffectRequirements;

            internal sealed class RequirementsTwo : IEffectRequirements;

            internal static class BoxedExecution
            {
                internal static void Run(
                    EffectRuntime<RequirementsTwo> runtime,
                    Deadline deadline,
                    System.Threading.CancellationToken cancellationToken)
                {
                    object boxed = new EffectContext<RequirementsOne, string>().Access(_ =>
                        new EffectContext<NoRequirements, string>().Sync(() => 1));
                    runtime.Run<string, int>(boxed, deadline, _ => "expired", cancellationToken);
                }
            }
            """
        );

        await Assert.That(result.CompilerDiagnostics.Length).IsEqualTo(1);
        await Assert.That(result.CompilerDiagnostics[0].Id).IsEqualTo("CS1503");
        var source = await DiagnosticSourceAsync(
            result.CompilerDiagnostics[0],
            CancellationToken.None
        );
        await Assert.That(source).IsEqualTo("boxed");
        await AssertIds(result.AnalyzerDiagnostics);
    }
}
