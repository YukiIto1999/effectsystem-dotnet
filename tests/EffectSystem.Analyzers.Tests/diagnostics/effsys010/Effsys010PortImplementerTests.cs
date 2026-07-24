using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>純粋核 port 実装型の能力保持診断</summary>
public sealed class Effsys010PortImplementerTests
{
    private const string PortImplementerProbeSource =
        """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IPort
            {
                Effect<NoRequirements, string, int> Read();
                IPort Decorate(IPort inner);
            }

            internal interface IResolver
            {
                bool TryGet(out IPort port);
            }

            internal interface IRequirePort : IEffectRequirements
            {
                IPort Port { get; }
                System.Collections.Generic.IReadOnlyList<IPort> Ports { get; }
                (IPort Port, int Other) Pair { get; }
                IResolver Resolver { get; }
            }

            internal sealed class Decorator : IPort
            {
                private readonly IPort _inner;

                internal Decorator(IPort inner)
                {
                    _inner = inner;
                    Inner = inner;
                }

                internal IPort Inner { get; }

                public Effect<NoRequirements, string, int> Read() => _inner.Read();

                public IPort Decorate(IPort inner)
                {
                    IPort local = inner;
                    return local;
                }
            }

            internal sealed class GenericDecorator<TInner> : IPort
                where TInner : IPort
            {
                private readonly TInner _inner;

                internal GenericDecorator(TInner inner)
                {
                    _inner = inner;
                }

                public Effect<NoRequirements, string, int> Read() => _inner.Read();

                public IPort Decorate(IPort inner) => inner;
            }

            internal abstract class AbstractContract
            {
                internal abstract IPort Port { get; }
            }

            internal partial class PartialContract
            {
                internal partial IPort Port { get; }
            }

            internal partial class PartialContract
            {
                internal partial IPort Port { get => throw new System.NotImplementedException(); }
            }

            internal static class Effects
            {
                internal static Effect<IRequirePort, string, int> AccessDirect() =>
                    new EffectContext<IRequirePort, string>().Access(requirements => requirements.Port.Read());

                internal static Effect<IRequirePort, string, int> AccessLocal() =>
                    new EffectContext<IRequirePort, string>().Access(requirements =>
                    {
                        IPort port = requirements.Port;
                        return port.Read();
                    });

                internal static Effect<IRequirePort, string, int> AccessPattern() =>
                    new EffectContext<IRequirePort, string>().Access(requirements =>
                        requirements switch
                        {
                            IRequirePort derived => derived.Port.Read(),
                        });

                internal static Effect<IRequirePort, string, int> AccessStructuredLocals() =>
                    new EffectContext<IRequirePort, string>().Access(requirements =>
                    {
                        foreach (IPort item in requirements.Ports)
                        {
                            _ = item;
                        }

                        (IPort fromTuple, _) = requirements.Pair;
                        requirements.Resolver.TryGet(out IPort fromOut);
                        return fromOut.Read().Bind(_ => fromTuple.Read());
                    });

                internal static Effect<IRequirePort, string, int> BindDerived(
                    Effect<IRequirePort, string, IPort> resolve) =>
                    resolve.Bind(port =>
                    {
                        IPort local = port;
                        return new EffectContext<IRequirePort, string>().Access(_ => local.Read());
                    });
            }

            internal sealed class Handler
            {
                internal Effect<IRequirePort, string, int> Read() =>
                    new EffectContext<IRequirePort, string>().Access(requirements => requirements.Port.Read());
            }
            """;

    /// <summary>純粋核 port 実装型の material 発生源に限定した EFFSYS010 発火</summary>
    [Test]
    public async Task Effsys010_prohibits_pure_layer_port_implementer_material_but_allows_contracts_and_effect_derived_values()
    {
        var diagnostics = await RunAnalyzer(PortImplementerProbeSource);

        var capabilityMaterial = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS010")
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText()
                .ToString(diagnostic.Location.SourceSpan))
            .ToArray();
        await Assert.That(capabilityMaterial).IsEquivalentTo([
            "_inner",
            "inner",
            "inner",
            "local",
            "Inner",
            "_inner",
            "inner",
            "inner",
        ]);
    }
}
