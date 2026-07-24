using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys012;

/// <summary>member durable storage の可変性診断</summary>
public sealed class Effsys012MemberStorageTests
{
    /// <summary>class の durable member 全形に対する EFFSYS012 診断</summary>
    [Test]
    public async Task Effsys012_covers_properties_events_and_captured_class_primary_constructor_parameters()
    {
        var diagnostics = await RunAnalyzer(
            """
            using System;
            using System.Collections.Generic;
            using System.Collections.Immutable;

            namespace Probe.Application;

            internal sealed class DurableState(HashSet<int> captured)
            {
                private static string WritableStatic { get; set; } = "fixed";
                private string Writable { get; set; } = "fixed";
                private string Initializable { get; init; } = "fixed";
                private HashSet<int> MutableInitializable { get; init; } = [];
                private HashSet<int> MutableGetOnly { get; } = [];

                internal event Action? Changed;
                internal event Action CustomChanged
                {
                    add { }
                    remove { }
                }

                internal int Count => captured.Count;

                internal static void Build(HashSet<int> parameter)
                {
                    var builder = ImmutableArray.CreateBuilder<int>();
                    builder.Add(parameter.Count);
                }
            }

            internal sealed class InitializedOnly(HashSet<int> input)
            {
                private readonly int _count = input.Count;
            }

            internal sealed record Snapshot(string Name);
            internal sealed record MutableSnapshot(HashSet<int> Values);
            """);

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS012")
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText()
                .ToString(diagnostic.Location.SourceSpan))
            .Order()
            .ToArray();
        await Assert.That(names).IsEquivalentTo([
            "Changed",
            "CustomChanged",
            "Writable",
            "WritableStatic",
        ]);
    }
}
