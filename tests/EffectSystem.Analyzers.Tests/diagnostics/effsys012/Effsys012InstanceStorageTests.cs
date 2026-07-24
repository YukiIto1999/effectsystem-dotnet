using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys012;

/// <summary>instance durable storage の再代入診断</summary>
public sealed class Effsys012InstanceStorageTests
{
    /// <summary>純粋核の再代入可能 instance field に対する EFFSYS012 発火</summary>
    [Test]
    public async Task Effsys012_prohibits_reassignable_instance_fields_in_pure_layers()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal sealed class MutableState
            {
                private int _replaceable;
                private readonly System.Collections.Generic.List<int> _mutableReference = [];
                private readonly string _immutable = "fixed";
            }
            """,
            """
            namespace Probe.Infrastructure;

            internal sealed class MutableAdapter
            {
                private int _allowed;
            }
            """);

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS012")
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText()
                .ToString(diagnostic.Location.SourceSpan))
            .Order()
            .ToArray();
        await Assert.That(names).IsEquivalentTo(["_replaceable"]);
    }

    /// <summary>重複する不変値型 storage に対する EFFSYS012 非発火</summary>
    [Test]
    public async Task Effsys012_allows_repeated_immutable_value_types()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal readonly record struct Coordinate(int X, int Y);

            internal readonly struct Bounds
            {
                private readonly Coordinate _minimum;
                private readonly Coordinate _maximum;
            }

            internal sealed class Shape
            {
                private readonly Bounds _bounds;
            }
            """);

        await Assert.That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS012")).IsEqualTo(0);
    }
}
