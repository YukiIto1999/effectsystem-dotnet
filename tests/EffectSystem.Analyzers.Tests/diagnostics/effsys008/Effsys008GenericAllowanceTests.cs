using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys008;

/// <summary>generic default の対象型判別</summary>
public sealed class Effsys008GenericAllowanceTests
{
    /// <summary>Effect 以外の generic default に対する EFFSYS008 非発火</summary>
    [Test]
    public async Task Effsys008_allows_non_effect_generic_defaults_and_constructed_effect_properties()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal static class SafeProperties
            {
                internal static string EmptyText => Defaults<string>.Value;

                internal static Effect<NoRequirements, string, int> Constructed =>
                    new Effect<NoRequirements, string, int>(true);

                internal static string DefaultText() => GenericDefault<string>();

                internal static System.DateTime NewValue() => GenericNew<System.DateTime>();

                internal static string LocalText() => GenericLocal<string>();

                internal static string? ArrayText() => GenericArray<string>();

                internal static string FieldText() => GenericField<string>();

                internal static Effect<NoRequirements, string, int> ConstructedThroughAccessor() =>
                    Accessor(() => new Effect<NoRequirements, string, int>(true));

                private static T GenericDefault<T>() => default!;

                private static T GenericNew<T>() where T : new() => new T();

                private static T GenericLocal<T>()
                {
                    T value = default!;
                    return value;
                }

                private static T GenericArray<T>() => (new T[1])[0];

                private static T GenericField<T>() => new GenericStorage<T>().Value;

                private static T Accessor<T>(System.Func<T> read) => read();

                private static class Defaults<T>
                {
                    internal static T Value => default!;
                }

                private sealed class GenericStorage<T>
                {
                    internal T Value;
                }
            }
            """
        );

        await AssertIds(diagnostics);
    }
}
