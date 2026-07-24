using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys004;

/// <summary>要求能力 accessor の許容判定</summary>
public sealed class Effsys004AccessorTests
{
    private const string RequirementsAccessorProbeSource =
        """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IPort
            {
                Effect<NoRequirements, string, int> Read();
                int ReadValue();
            }

            internal interface IRequirePort : IEffectRequirements
            {
                IPort Port { get; }
            }

            internal static class PortCap
            {
                internal static Effect<TRequirements, string, int> Read<TRequirements>()
                    where TRequirements : IRequirePort =>
                    new EffectContext<TRequirements, string>().Access(requirements => requirements.Port.Read());
            }

            internal static class PureEffect
            {
                internal static Effect<NoRequirements, string, int> AddOne(int value) =>
                    new EffectContext<NoRequirements, string>().Sync(() => value + 1);

                internal static Effect<NoRequirements, string, int> CountValues(
                    System.Collections.Generic.IReadOnlyList<int> values,
                    System.Collections.Generic.IReadOnlyDictionary<string, int> map,
                    System.Collections.Generic.IReadOnlySet<int> set) =>
                    new EffectContext<NoRequirements, string>().Sync(() => values.Count + map.Count + set.Count);

                internal static Effect<NoRequirements, string, int> CountPorts(
                    System.Func<IPort, bool> predicate) =>
                    new EffectContext<NoRequirements, string>().Sync(() =>
                        predicate(null!) ? 1 : 0);

                internal static Effect<NoRequirements, string, bool> UseNestedLambdaParameter() =>
                    new EffectContext<NoRequirements, string>().Sync(() =>
                        ((System.Func<IPort, bool>)(port => port is not null))(null!));

                internal static Effect<NoRequirements, string, int> UseLocalFunctionValue()
                {
                    int ReadValue()
                    {
                        IPort? local = null;
                        return local is null ? 0 : local.ReadValue();
                    }

                    System.Func<int> read = ReadValue;
                    return new EffectContext<NoRequirements, string>().Sync(read);
                }

                internal static Effect<IRequirePort, string, int> UseNestedCapabilityEffect() =>
                    new EffectContext<IRequirePort, string>().Access(requirements =>
                        new EffectContext<NoRequirements, string>().Sync(() => requirements.Port.ReadValue()));

                internal static Effect<IRequirePort, string, int> UseNestedCapabilityLocal() =>
                    new EffectContext<IRequirePort, string>().Access(requirements =>
                    {
                        var port = requirements.Port;
                        return new EffectContext<NoRequirements, string>().Sync(() => port.ReadValue());
                    });

                internal static Effect<IRequirePort, string, int> UseCapabilityDelegateLocal() =>
                    new EffectContext<IRequirePort, string>().Access(requirements =>
                    {
                        System.Func<int> read = requirements.Port.ReadValue;
                        return new EffectContext<NoRequirements, string>().Sync(read);
                    });

                internal static Effect<NoRequirements, string, int> OverwriteCapturedDelegate(IPort port)
                {
                    System.Func<int> read = port.ReadValue;
                    read = () => 0;
                    return new EffectContext<NoRequirements, string>().Sync(read);
                }

                internal static Effect<IRequirePort, string, int> UseCapabilityResult(
                    Effect<IRequirePort, string, IPort> resolve) =>
                    resolve.Bind(port => new EffectContext<IRequirePort, string>().Access(_ => port.Read()));
            }

            internal sealed class RequirementHandler
            {
                internal Effect<IRequirePort, string, int> Read() =>
                    new EffectContext<IRequirePort, string>().Access(requirements => requirements.Port.Read());
            }
            """;

    private const string LookalikeAccessorProbeSource =
            """
            using EffectSystem.Domain;

            namespace EffectSystem.Domain
            {
                internal readonly struct EffectContext<TRequirements>
                    where TRequirements : IEffectRequirements
                {
                    internal Effect<TRequirements, string, TValue> Access<TValue>(
                        System.Func<TRequirements, Effect<NoRequirements, string, TValue>> read) => new(true);
                }
            }

            namespace Lookalike
            {
                using EffectSystem.Domain;

                internal readonly struct EffectContext<TRequirements, TFailure>
                    where TRequirements : IEffectRequirements
                {
                    internal Effect<TRequirements, TFailure, TValue> Access<TValue>(
                        System.Func<TRequirements, Effect<NoRequirements, TFailure, TValue>> read) => new(true);
                }
            }

            namespace Probe.Application
            {
                internal static class LookalikeAccess
                {
                    internal static Effect<IRequirePort, string, int> WrongArity(IPort port) =>
                        new EffectSystem.Domain.EffectContext<IRequirePort>().Access(requirements =>
                        {
                            _ = port.ReadValue();
                            return new Effect<NoRequirements, string, int>(true);
                        });

                    internal static Effect<IRequirePort, string, int> WrongNamespace(IPort port) =>
                        new Lookalike.EffectContext<IRequirePort, string>().Access(requirements =>
                        {
                            _ = port.ReadValue();
                            return new Effect<NoRequirements, string, int>(true);
                        });

                    internal static Effect<IRequirePort, string, int> StaticOverload(IPort port) =>
                        EffectContext<IRequirePort, string>.Access(requirements =>
                        {
                            _ = port.ReadValue();
                            return new Effect<NoRequirements, string, int>(true);
                        }, true);
                }
            }
            """;

    /// <summary>要求型 accessor 内の純粋値捕捉に対する EFFSYS004 非発火</summary>
    [Test]
    public async Task Effsys004_allows_requirements_accessors_and_pure_value_captures()
    {
        var diagnostics = await RunAnalyzer(
            RequirementsAccessorProbeSource,
            LookalikeAccessorProbeSource);

        await AssertIds(diagnostics);
    }
}
