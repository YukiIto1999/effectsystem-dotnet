using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>全 layer に残る要求型消去診断</summary>
public sealed class Effsys003LayerSeamTests
{
    private const string ResidualLayerSeamProbeSource =
        """
            using EffectSystem.Domain;

            namespace Probe
            {
                internal interface IClock
                {
                    Effect<NoRequirements, string, int> Now();
                }

                internal interface IIdMint
                {
                    Effect<NoRequirements, string, int> Next();
                }

                internal interface IRequireClock : IEffectRequirements
                {
                    IClock Clock { get; }
                }

                internal interface IRequireIdMint : IEffectRequirements
                {
                    IIdMint IdMint { get; }
                }

                internal sealed class BothEnvironment : IRequireClock, IRequireIdMint
                {
                    public IClock Clock => throw new System.NotImplementedException();
                    public IIdMint IdMint => throw new System.NotImplementedException();
                }

                internal static class Clock
                {
                    internal static Effect<TRequirements, string, int> Now<TRequirements>()
                        where TRequirements : IRequireClock => new Effect<TRequirements, string, int>(true);
                }

                internal static class IdMint
                {
                    internal static Effect<TRequirements, string, int> Next<TRequirements>()
                        where TRequirements : IRequireIdMint => new Effect<TRequirements, string, int>(true);
                }
            }

            namespace Probe.Domain
            {
                internal static class DomainComposition
                {
                    internal static Effect<TRequirements, string, int> Bind<TRequirements>()
                        where TRequirements : IRequireClock =>
                        Clock.Now<TRequirements>().Bind(_ =>
                            (Effect<TRequirements, string, int>)(object)IdMint.Next<BothEnvironment>());

                    internal static Effect<TRequirements, string, int> Access<TRequirements>()
                        where TRequirements : IRequireClock =>
                        new EffectContext<TRequirements, string>().Access(requirements =>
                            ((IRequireIdMint)requirements).IdMint.Next());
                }
            }

            namespace Probe.Application
            {
                internal static class ApplicationComposition
                {
                    internal static Effect<TRequirements, string, int> Bind<TRequirements>()
                        where TRequirements : IRequireClock =>
                        Clock.Now<TRequirements>().Bind(_ =>
                            (Effect<TRequirements, string, int>)(dynamic)IdMint.Next<BothEnvironment>());

                    internal static Effect<TRequirements, string, int> Access<TRequirements>()
                        where TRequirements : IRequireClock =>
                        new EffectContext<TRequirements, string>().Access(requirements =>
                            ((IRequireIdMint)requirements).IdMint.Next());
                }
            }

            namespace Probe.Infrastructure
            {
                internal static class InfrastructureComposition
                {
                    internal static Effect<TRequirements, string, int> Bind<TRequirements>()
                        where TRequirements : IRequireClock =>
                        Clock.Now<TRequirements>().Bind(_ =>
                            (Effect<TRequirements, string, int>)(object)IdMint.Next<BothEnvironment>());

                    internal static Effect<TRequirements, string, int> Access<TRequirements>()
                        where TRequirements : IRequireClock =>
                        new EffectContext<TRequirements, string>().Access(requirements =>
                            ((IRequireIdMint)requirements).IdMint.Next());
                }
            }

            namespace Probe.Composition
            {
                internal static class BoundaryComposition
                {
                    internal static Effect<TRequirements, string, int> Bind<TRequirements>()
                        where TRequirements : IRequireClock =>
                        Clock.Now<TRequirements>().Bind(_ =>
                            (Effect<TRequirements, string, int>)(dynamic)IdMint.Next<BothEnvironment>());

                    internal static Effect<TRequirements, string, int> Access<TRequirements>()
                        where TRequirements : IRequireClock =>
                        new EffectContext<TRequirements, string>().Access(requirements =>
                            ((IRequireIdMint)requirements).IdMint.Next());
                }
            }
            """;

    /// <summary>全 layer の残存要求型消去経路に対する EFFSYS003 発火</summary>
    [Test]
    public async Task Effsys003_detects_residual_seams_in_all_layers()
    {
        var diagnostics = await RunAnalyzer(ResidualLayerSeamProbeSource);

        await AssertCounts(diagnostics, ("EFFSYS003", 8), ("EFFSYS009", 4));
    }
}
