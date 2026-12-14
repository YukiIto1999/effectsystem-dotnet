using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>callback parameter の能力保持診断</summary>
public sealed class Effsys010CallbackTests
{
    /// <summary>名前付き callback parameter の宣言型に基づく EFFSYS010 診断</summary>
    [Test]
    public async Task Effsys010_does_not_sanitize_named_callback_parameters()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IPort
            {
                Effect<NoRequirements, string, int> Read();
            }

            internal interface IRequirePort : IEffectRequirements
            {
                IPort Port { get; }
            }

            internal static class MixedUse
            {
                internal static Effect<IRequirePort, string, int> Access() =>
                    new EffectContext<IRequirePort, string>().Access(ReadRequirement);

                internal static Effect<NoRequirements, string, int> Direct(object hidden) =>
                    ReadRequirement((IRequirePort)hidden);

                private static Effect<NoRequirements, string, int> ReadRequirement(
                    IRequirePort requirements) =>
                    requirements.Port.Read();
            }
            """
        );

        var declarations = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS010")
            .ToImmutableArray();
        await Assert.That(declarations.Length).IsEqualTo(1);
        var source = await DiagnosticSourceAsync(declarations[0], CancellationToken.None);
        await Assert.That(source).IsEqualTo("requirements");
        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS003"))
            .IsEqualTo(1);
    }
}
