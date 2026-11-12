using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys011;

/// <summary>raw thunk factory 呼出しの診断</summary>
public sealed class Effsys011FactoryCallTests
{
    private const string RawThunkFactoryProbeSource =
            """
            using System.Threading.Tasks;
            using EffectSystem.Domain;

            namespace Probe.Application
            {
                internal static class Authoring
                {
                    internal static Effect<NoRequirements, string, int> Sync() =>
                        new EffectContext<NoRequirements, string>().Sync(() => 1);

                    internal static Effect<NoRequirements, string, int> Try()
                    {
                        var fx = new EffectContext<NoRequirements, string>();
                        return fx.Try(
                            (_, _, _) => new ValueTask<int>(1),
                            exception => exception.Message);
                    }

                    internal static Effect<NoRequirements, string, int> AcquireRelease()
                    {
                        var fx = new EffectContext<NoRequirements, string>();
                        return fx.AcquireRelease(
                            fx.Sync(() => 1),
                            (_, _) => ValueTask.CompletedTask,
                            value => fx.Sync(() => value));
                    }
                }
            }

            namespace Probe.Infrastructure
            {
                internal static class Adapter
                {
                    internal static Effect<NoRequirements, string, int> Sync() =>
                        new EffectContext<NoRequirements, string>().Sync(() => 1);

                    internal static Effect<NoRequirements, string, int> Try() =>
                        new EffectContext<NoRequirements, string>().Try(
                            (_, _, _) => new ValueTask<int>(1),
                            exception => exception.Message);
                }
            }

            namespace Probe.Composition
            {
                internal static class Wiring
                {
                    internal static Effect<NoRequirements, string, int> Sync() =>
                        new EffectContext<NoRequirements, string>().Sync(() => 1);
                }
            }

            namespace EffectSystem.Domain
            {
                internal readonly struct EffectContext<TRequirements>
                    where TRequirements : IEffectRequirements
                {
                    internal Effect<TRequirements, string, TValue> Sync<TValue>(
                        System.Func<TValue> compute) => new(true);
                }
            }

            namespace Lookalike
            {
                using EffectSystem.Domain;

                internal readonly struct EffectContext<TRequirements, TFailure>
                    where TRequirements : IEffectRequirements
                {
                    internal Effect<TRequirements, TFailure, TValue> Sync<TValue>(
                        System.Func<TValue> compute) => new(true);
                }
            }

            namespace Probe.Application
            {
                internal static class LookalikeAuthoring
                {
                    internal static Effect<NoRequirements, string, int> WrongArity() =>
                        new EffectSystem.Domain.EffectContext<NoRequirements>().Sync(() => 1);

                    internal static Effect<NoRequirements, string, int> WrongNamespace() =>
                        new Lookalike.EffectContext<NoRequirements, string>().Sync(() => 1);

                    internal static Effect<NoRequirements, string, int> StaticOverload() =>
                        EffectContext<NoRequirements, string>.Sync(() => 1, true);
                }
            }
            """;

    /// <summary>純粋核の raw thunk factory 呼出しに限定した EFFSYS011 発火</summary>
    [Test]
    public async Task Effsys011_prohibits_raw_thunk_factories_only_in_pure_layers()
    {
        var diagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Consumer",
            RawThunkFactoryProbeSource);

        await Assert.That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS011")).IsEqualTo(5);
        var rawThunkSources = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS011")
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText()
                .ToString(diagnostic.Location.SourceSpan))
            .ToArray();
        await Assert.That(rawThunkSources
                .All(source => !source.StartsWith("Effect<", StringComparison.Ordinal)))
            .IsTrue();
        await Assert.That(rawThunkSources
                .Any(source => source.StartsWith("fx.Try(", StringComparison.Ordinal)))
            .IsTrue();
    }
}
