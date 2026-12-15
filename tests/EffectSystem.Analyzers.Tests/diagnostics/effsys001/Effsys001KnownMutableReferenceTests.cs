using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>既知の可変参照型に関する原始効果診断</summary>
public sealed class Effsys001KnownMutableReferenceTests
{
    /// <summary>純粋核外の凍結済み JsonSerializerOptions 公開に対する EFFSYS001 非発火</summary>
    [Test]
    public async Task Effsys001_allows_real_frozen_json_options_publishers_outside_pure_layers()
    {
        var diagnostics = await RunAnalyzerWithReferenceAssembly(
            """
            namespace TypeModeling.Domain
            {
                public static class FrozenJsonOptions
                {
                    public static System.Text.Json.JsonSerializerOptions Frozen(
                        System.Text.Json.JsonSerializerOptions options)
                    {
                        options.MakeReadOnly(true);
                        return options;
                    }
                }
            }
            """,
            """
            namespace External
            {
                using System.Text.Json;

                internal static class JsonFormats
                {
                    internal static readonly JsonSerializerOptions Field =
                        TypeModeling.Domain.FrozenJsonOptions.Frozen(new());
                    internal static JsonSerializerOptions Property { get; } =
                        TypeModeling.Domain.FrozenJsonOptions.Frozen(new());
                }
            }

            namespace Probe.Application
            {
                internal static class Reads
                {
                    internal static object Field() => External.JsonFormats.Field;
                    internal static object Property() => External.JsonFormats.Property;
                }
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS001"))
            .IsEqualTo(0);
        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS012"))
            .IsEqualTo(0);
    }

    /// <summary>既知の可変参照型を返す純粋核 member への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_tracks_known_mutable_reference_types_only_from_pure_layers()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace External
            {
                internal static class MutableGlobals
                {
                    internal static readonly System.Text.Json.JsonSerializerOptions Json = new();
                    internal static readonly System.Threading.AsyncLocal<int> Async = new();
                    internal static readonly System.Threading.ThreadLocal<int> Thread = new();
                    internal static readonly System.Lazy<int> Lazy = new(() => 1);
                }
            }

            namespace Probe.Application
            {
                internal static class Reads
                {
                    internal static object Json() => External.MutableGlobals.Json;
                    internal static object Async() => External.MutableGlobals.Async;
                    internal static object Thread() => External.MutableGlobals.Thread;
                    internal static object Lazy() => External.MutableGlobals.Lazy;
                }
            }

            namespace Probe.Infrastructure
            {
                internal static class MutableAdapter
                {
                    private static readonly System.Text.Json.JsonSerializerOptions Json = new();
                    internal static object Read() => Json;
                }
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS001"))
            .IsEqualTo(4);
        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS012"))
            .IsEqualTo(0);
    }
}
