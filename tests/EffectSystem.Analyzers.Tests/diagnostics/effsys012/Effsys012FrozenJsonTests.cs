using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys012;

/// <summary>凍結済み JSON 設定の例外判定</summary>
public sealed class Effsys012FrozenJsonTests
{
    /// <summary>正規 FrozenJsonOptions.Frozen field に限定した EFFSYS012 非発火</summary>
    [Test]
    public async Task Effsys012_allows_only_real_top_level_frozen_json_options_fields()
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
            namespace Probe.Application
            {
                using System.Text.Json;
                using TypeModeling.Domain;

                internal sealed class JsonFormats
                {
                    private static readonly JsonSerializerOptions StaticInline = new();
                    private static readonly JsonSerializerOptions StaticFrozen =
                        FrozenJsonOptions.Frozen(new());
                    private static readonly JsonSerializerOptions NestedFactory =
                        Identity(FrozenJsonOptions.Frozen(new()));
                    private readonly JsonSerializerOptions _instanceInline = new();
                    private readonly JsonSerializerOptions _instanceFrozen =
                        FrozenJsonOptions.Frozen(new());

                    internal static JsonSerializerOptions ReadInline() => StaticInline;
                    internal static JsonSerializerOptions ReadFrozen() => StaticFrozen;
                    private static JsonSerializerOptions Identity(JsonSerializerOptions options) => options;
                }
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
        await Assert.That(names).IsEquivalentTo(["NestedFactory", "StaticInline"]);
        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS001"))
            .IsEqualTo(0);
    }

    /// <summary>同名 FrozenJsonOptions 偽装に対する EFFSYS012 発火</summary>
    [Test]
    public async Task Effsys012_rejects_same_named_frozen_json_options_spoof()
    {
        var diagnostics = await RunAnalyzer(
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

            namespace Probe.Application
            {
                using System.Text.Json;

                internal static class FrozenJsonOptions
                {
                    internal static JsonSerializerOptions Frozen(JsonSerializerOptions options) => options;
                }

                internal static class JsonFormats
                {
                    private static readonly JsonSerializerOptions SpoofedField =
                        FrozenJsonOptions.Frozen(new());
                    private static JsonSerializerOptions SpoofedProperty { get; } =
                        FrozenJsonOptions.Frozen(new());
                }
            }
            """
        );

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS012")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .ToArray();
        await Assert.That(names).IsEquivalentTo(["SpoofedField", "SpoofedProperty"]);
    }

    /// <summary>正規 FrozenJsonOptions.Frozen property に対する EFFSYS012 非発火</summary>
    [Test]
    public async Task Effsys012_allows_real_top_level_frozen_json_options_static_property()
    {
        var diagnostics = await RunAnalyzer(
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

            namespace Probe.Application
            {
                using System.Text.Json;

                internal static class JsonFormats
                {
                    private static JsonSerializerOptions Frozen { get; } =
                        TypeModeling.Domain.FrozenJsonOptions.Frozen(new());
                }
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS012"))
            .IsEqualTo(0);
    }
}
