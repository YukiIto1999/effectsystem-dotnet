using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>runtime 型からの能力 cast 診断</summary>
public sealed class Effsys003CastTests
{
    /// <summary>runtime 型から dependency interface への復元 cast 診断</summary>
    [Test]
    public async Task Effsys003_prohibits_dependency_interface_recovery_from_runtime_types()
    {
        var diagnostics = await RunAnalyzer("""
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IDataStore
            {
                Effect<NoRequirements, string, int> Execute();
            }

            internal abstract class StoreBase;

            internal static class CapabilityRecovery
            {
                internal static void Recover(
                    object objValue,
                    dynamic dynamicValue,
                    System.ValueType valueType,
                    StoreBase baseValue)
                {
                    _ = (IDataStore)objValue;
                    _ = objValue as IDataStore;
                    _ = objValue is IDataStore;
                    _ = objValue is IDataStore store;
                    _ = (IDataStore)dynamicValue;
                    _ = (IDataStore)valueType;
                    _ = (IDataStore)baseValue;
                }
            }
            """);

        await AssertCounts(diagnostics, ("EFFSYS003", 7));
    }

    private const string DataInterfaceAndBoundaryRecoveryProbeSource =
        """
            using EffectSystem.Domain;

            namespace Probe
            {
                internal interface IDataStore
                {
                    Effect<NoRequirements, string, int> Execute();
                }

                internal interface IPort<out TValue>
                {
                    TValue Read();
                }

                internal class DataStore : IDataStore
                {
                    public Effect<NoRequirements, string, int> Execute() =>
                        new Effect<NoRequirements, string, int>(true);
                }

                internal class DataStoreDecorator : IDataStore
                {
                    public Effect<NoRequirements, string, int> Execute() =>
                        new Effect<NoRequirements, string, int>(true);
                }
            }

            namespace Probe.Application
            {
                internal static class AllowedConversions
                {
                    internal static void FromImplementation(DataStore implementation)
                    {
                        IDataStore implicitUpcast = implementation;
                        _ = (IDataStore)implementation;
                        _ = implicitUpcast;
                    }

                    internal static void FromDecorator(DataStoreDecorator decorator) =>
                        _ = (IDataStore)decorator;

                    internal static void FromDerivedValue(IDataStore derived)
                    {
                        _ = (IDataStore)derived;
                        _ = derived is IDataStore;
                    }

                    internal static void FromCovariantPort(IPort<string> source)
                    {
                        IPort<object> implicitUpcast = source;
                        _ = (IPort<object>)source;
                        _ = source is IPort<object>;
                        _ = implicitUpcast;
                    }

                    internal static void DataInterfaces(object hidden)
                    {
                        _ = (System.Collections.Generic.IReadOnlyList<int>)hidden;
                        _ = hidden as System.Collections.Generic.IReadOnlyCollection<int>;
                        _ = hidden is System.Collections.Generic.IEnumerable<int>;
                    }
                }
            }

            namespace Probe.Infrastructure
            {
                internal static class Adapter
                {
                    internal static void Recover(object hidden)
                    {
                        _ = (IDataStore)hidden;
                        _ = hidden as IDataStore;
                        _ = hidden is IDataStore;
                    }
                }
            }

            namespace Probe.Composition
            {
                internal static class Boundary
                {
                    internal static void Recover(object hidden)
                    {
                        _ = (IDataStore)hidden;
                        _ = hidden as IDataStore;
                        _ = hidden is IDataStore;
                    }
                }
            }
            """;

    /// <summary>静的に実装済みの data interface 変換に対する EFFSYS003 非発火</summary>
    [Test]
    public async Task Effsys003_allows_data_interfaces_implemented_sources_and_boundary_recovery()
    {
        var diagnostics = await RunAnalyzer(DataInterfaceAndBoundaryRecoveryProbeSource);

        await AssertIds(diagnostics);
    }
}
