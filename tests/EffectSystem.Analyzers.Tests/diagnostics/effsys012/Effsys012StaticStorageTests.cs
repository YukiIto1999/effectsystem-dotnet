using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys012;

/// <summary>静的 durable storage の可変性診断</summary>
public sealed class Effsys012StaticStorageTests
{
    /// <summary>可変 static storage 宣言ごとの単一診断</summary>
    [Test]
    public async Task Effsys012_reports_mutable_static_storage_once_at_declaration()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal static class MutableState
            {
                private static int _counter;
                private static int Current { get; set; }
                private static readonly System.Collections.Generic.List<int> Values = [];
                private static System.Collections.Generic.List<int> PropertyValues { get; } = [];

                internal static int Read() => _counter + Current;
                internal static void Add() => Values.Add(1);
                internal static int Count() => Values.Count;
                internal static void AddProperty() => PropertyValues.Add(1);
                internal static int CountProperty() => PropertyValues.Count;
            }
            """
        );

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS012")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .Order()
            .ToArray();
        await Assert
            .That(names)
            .IsEquivalentTo(["Current", "PropertyValues", "Values", "_counter"]);
        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS001"))
            .IsEqualTo(0);
    }

    /// <summary>再帰的に凍結された static collection の可変性境界</summary>
    [Test]
    public async Task Effsys012_rejects_mutable_static_fields_and_accepts_recursive_frozen_collections()
    {
        var diagnostics = await RunAnalyzer(
            """
            using System.Collections.Frozen;
            using System.Collections.Generic;

            namespace Probe.Domain;

            internal static class Lookups
            {
                private static readonly HashSet<string> MutableSet = [];
                private static readonly FrozenSet<string> FrozenSet = new[] { "fixed" }.ToFrozenSet();
                private static readonly FrozenDictionary<string, int> FrozenMap =
                    new Dictionary<string, int> { ["fixed"] = 1 }.ToFrozenDictionary();
                private static readonly FrozenDictionary<string, List<int>> FrozenMapWithMutableValues =
                    new Dictionary<string, List<int>> { ["mutable"] = [] }.ToFrozenDictionary();
            }
            """
        );

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS012")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .Order()
            .ToArray();
        await Assert.That(names).IsEquivalentTo(["FrozenMapWithMutableValues", "MutableSet"]);
    }
}
