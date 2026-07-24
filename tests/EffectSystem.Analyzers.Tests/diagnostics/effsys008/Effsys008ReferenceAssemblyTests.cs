using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys008;

/// <summary>参照 assembly 内の未構築 Effect 境界</summary>
public sealed class Effsys008ReferenceAssemblyTests
{
    private const string GenericDefaultReferenceProbeSource =
            """
            namespace ExternalDefaults;

            public static class GenericDefault
            {
                public static T Create<T>() => default!;
            }

            public static class GenericDefaults<T>
            {
                public static T Value => default!;
            }

            public static class GenericZeroInitialization
            {
                public static T New<T>() where T : new() => new T();

                public static T Local<T>()
                {
                    T value = default!;
                    return value;
                }

                public static T Array<T>() => (new T[1])[0];

                public static T Field<T>() => new Storage<T>().Value;

                private sealed class Storage<T>
                {
                    internal T Value;
                }
            }
            """;

    private const string ReferenceAssemblyConsumerProbeSource =
            """
            using ExternalDefaults;
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal static class Consumer
            {
                internal static Effect<NoRequirements, string, int> Create() =>
                    GenericDefault.Create<Effect<NoRequirements, string, int>>();

                internal static Effect<NoRequirements, string, int> Read() =>
                    GenericDefaults<Effect<NoRequirements, string, int>>.Value;

                internal static Effect<NoRequirements, string, int> CreateWithNew() =>
                    GenericZeroInitialization.New<Effect<NoRequirements, string, int>>();

                internal static Effect<NoRequirements, string, int> CreateFromLocal() =>
                    GenericZeroInitialization.Local<Effect<NoRequirements, string, int>>();

                internal static Effect<NoRequirements, string, int> CreateFromArray() =>
                    GenericZeroInitialization.Array<Effect<NoRequirements, string, int>>();

                internal static Effect<NoRequirements, string, int> CreateFromField() =>
                    GenericZeroInitialization.Field<Effect<NoRequirements, string, int>>();
            }
            """;

    /// <summary>参照 assembly の generic default 本体に対する走査停止</summary>
    [Test]
    public async Task Effsys008_does_not_scan_reference_assembly_generic_default_bodies()
    {
        var diagnostics = await RunAnalyzerWithReferenceAssembly(
            GenericDefaultReferenceProbeSource,
            ReferenceAssemblyConsumerProbeSource);

        await AssertIds(diagnostics);
    }
}
