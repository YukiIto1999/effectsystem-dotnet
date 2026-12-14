using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>参照 assembly における要求追跡境界</summary>
public sealed class Effsys003ReferenceAssemblyTests
{
    /// <summary>参照 assembly の method group 本体に対する追跡停止</summary>
    [Test]
    public async Task Effsys003_does_not_scan_reference_assembly_method_group_bodies()
    {
        var diagnostics = await RunAnalyzerWithReferenceAssembly(
            """
            using EffectSystem.Domain;

            namespace ExternalCallbacks;

            public interface IRequireClock : IEffectRequirements;

            public interface IRequireIdMint : IEffectRequirements;

            public sealed class BothEnvironment : IRequireClock, IRequireIdMint;

            public static class Effects
            {
                public static Effect<TRequirements, string, int> Clock<TRequirements>()
                    where TRequirements : IRequireClock => new Effect<TRequirements, string, int>(true);

                public static Effect<TRequirements, string, int> Id<TRequirements>()
                    where TRequirements : IRequireIdMint => new Effect<TRequirements, string, int>(true);
            }

            public static class Callback
            {
                public static Effect<TRequirements, string, int> Launder<TRequirements>(int _)
                    where TRequirements : IRequireClock =>
                    (Effect<TRequirements, string, int>)(object)Effects.Id<BothEnvironment>();
            }
            """,
            """
            using ExternalCallbacks;
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal static class Composition
            {
                internal static Effect<TRequirements, string, int> Bind<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Effects.Clock<TRequirements>().Bind(Callback.Launder<TRequirements>);
            }
            """
        );

        await AssertIds(diagnostics);
    }
}
