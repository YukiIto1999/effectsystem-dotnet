using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>composition 境界の port 実装型判定</summary>
public sealed class Effsys010BoundaryImplementerTests
{
    /// <summary>純粋核実装型の constructor injected port に対する EFFSYS010 発火</summary>
    [Test]
    public async Task Effsys010_prohibits_constructor_injected_port_material_in_pure_layer_implementers()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface ICounterPort
            {
                Effect<NoRequirements, string, int> Next();
            }

            internal sealed class HiddenCounter : ICounterPort
            {
                private readonly ICounterPort _inner;

                internal HiddenCounter(ICounterPort inner)
                {
                    _inner = inner;
                }

                public Effect<NoRequirements, string, int> Next()
                {
                    ICounterPort local = _inner;
                    return local.Next();
                }
            }
            """
        );

        var declarations = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS010")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .ToArray();
        await Assert.That(declarations).IsEquivalentTo(["_inner", "inner", "local"]);
    }

    /// <summary>composition 境界の port 実装に対する EFFSYS010 非発火</summary>
    [Test]
    public async Task Effsys010_allows_port_implementers_at_composition_boundaries()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe
            {
                internal interface ICounterPort
                {
                    Effect<NoRequirements, string, int> Next();
                }
            }

            namespace Probe.Composition
            {
                internal sealed class CounterDecorator : ICounterPort
                {
                    private readonly ICounterPort _inner;

                    internal CounterDecorator(ICounterPort inner)
                    {
                        _inner = inner;
                    }

                    public Effect<NoRequirements, string, int> Next() => _inner.Next();
                }
            }

            namespace Probe.Infrastructure
            {
                internal sealed class CounterAdapter : ICounterPort
                {
                    private readonly ICounterPort _inner;

                    internal CounterAdapter(ICounterPort inner)
                    {
                        _inner = inner;
                    }

                    public Effect<NoRequirements, string, int> Next() => _inner.Next();
                }
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS010"))
            .IsEqualTo(0);
    }
}
