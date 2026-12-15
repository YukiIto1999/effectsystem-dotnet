using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>要求能力 marker の assembly 帰属に関する分類診断</summary>
public sealed class Effsys010RequirementsMarkerSpoofingTests
{
    /// <summary>consumer source が偽装した marker の能力 member の報告</summary>
    [Test]
    public async Task Effsys010_rejects_source_owned_requirements_marker_spoof()
    {
        var diagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Consumer",
            """
            namespace EffectSystem.Domain
            {
                public interface IEffectRequirements
                {
                    int Read();
                }
            }

            namespace Probe.Domain
            {
                internal static class Use
                {
                    internal static void Capture(
                        global::EffectSystem.Domain.IEffectRequirements spoofedMarker)
                    {
                    }
                }
            }
            """
        );

        var diagnostics010 = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS010")
            .ToArray();
        await Assert.That(diagnostics010.Length).IsEqualTo(1);
        await Assert
            .That(await DiagnosticSourceAsync(diagnostics010[0], CancellationToken.None))
            .IsEqualTo("spoofedMarker");
    }

    /// <summary>consumer が参照する正規 marker 自体は能力として報告しないこと</summary>
    [Test]
    public async Task Effsys010_accepts_referenced_requirements_marker()
    {
        var diagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Consumer",
            """
            using EffectSystem.Domain;

            namespace Probe.Domain;

            internal static class Use
            {
                internal static void Capture(IEffectRequirements marker)
                {
                }
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS010"))
            .IsEqualTo(0);
    }

    /// <summary>EffectSystem 本体を解析するときだけの本体 source marker の受理</summary>
    [Test]
    public async Task Effsys010_accepts_definition_source_requirements_marker()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Domain;

            internal static class Use
            {
                internal static void Capture(IEffectRequirements marker)
                {
                }
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS010"))
            .IsEqualTo(0);
    }
}
