using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys012;

/// <summary>durable storage 診断メッセージの判別</summary>
public sealed class Effsys012MessageTests
{
    /// <summary>storage 制約ごとに異なる EFFSYS012 message</summary>
    [Test]
    public async Task Effsys012_message_distinguishes_reassignment_from_static_immutability()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal sealed class State
            {
                private byte[] _payload = [];
            }
            """
        );

        var diagnostic = diagnostics.Single(candidate => candidate.Id == "EFFSYS012");
        await Assert
            .That(diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture))
            .IsEqualTo(
                "純粋核の durable storage _payload は再代入不可にし、static は不変型に限る。可変状態は infrastructure の adapter に置く。"
            );
    }
}
