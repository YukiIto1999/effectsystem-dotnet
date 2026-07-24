using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>pattern 能力復元の対象型判別</summary>
public sealed class Effsys003PatternBoundaryTests
{
    private const string SwitchStatementBoundaryProbeSource =
        """
            namespace Probe
            {
                internal interface ICounterPort
                {
                    int Next { get; }
                }

                internal sealed class Counter : ICounterPort
                {
                    public int Next => 1;
                }

                internal sealed class DataValue
                {
                    internal int Value => 1;
                }
            }

            namespace Probe.Application
            {
                internal static class AllowedPatterns
                {
                    internal static int FromData(object source)
                    {
                        switch (source)
                        {
                            case DataValue { Value: var value }:
                                return value;
                            default:
                                return 0;
                        }
                    }

                    internal static int FromImplementation(Counter source)
                    {
                        switch (source)
                        {
                            case ICounterPort { Next: var value }:
                                return value;
                            default:
                                return 0;
                        }
                    }

                    internal static int FromMaterialDeclaration(object source)
                    {
                        switch (source)
                        {
                            case ICounterPort capability:
                                return capability.Next;
                            default:
                                return 0;
                        }
                    }

                    internal static int FromLogicalMaterialDeclaration(object source)
                    {
                        switch (source)
                        {
                            case not null and ICounterPort capability:
                                return capability.Next;
                            default:
                                return 0;
                        }
                    }
                }
            }
            """;

    /// <summary>switch pattern の source 型に基づく能力復元境界</summary>
    [Test]
    public async Task Effsys003_switch_statement_patterns_preserve_data_implemented_and_material_boundaries()
    {
        var diagnostics = await RunAnalyzer(SwitchStatementBoundaryProbeSource);

        await AssertIds(diagnostics, "EFFSYS010", "EFFSYS010");
    }

    /// <summary>data interface の switch pattern に対する EFFSYS003 非発火</summary>
    [Test]
    public async Task Effsys003_allows_switch_patterns_for_data_and_statically_implemented_types()
    {
        var diagnostics = await RunAnalyzer("""
            namespace Probe
            {
                internal interface ICounterPort
                {
                    int Next { get; }
                }

                internal sealed class Counter : ICounterPort
                {
                    public int Next => 1;
                }

                internal sealed class DataValue
                {
                    internal int Value => 1;
                }
            }

            namespace Probe.Application
            {
                internal static class AllowedPatterns
                {
                    internal static int FromImplementation(Counter source) =>
                        source switch
                        {
                            ICounterPort { Next: var value } => value,
                            _ => 0,
                        };

                    internal static int FromCollection(object source) =>
                        source switch
                        {
                            System.Collections.Generic.IReadOnlyCollection<int> { Count: var count } => count,
                            _ => 0,
                        };

                    internal static int FromData(object source) =>
                        source switch
                        {
                            DataValue { Value: var value } => value,
                            _ => 0,
                        };

                    internal static int FromFrameworkValueInterface(object source) =>
                        source switch
                        {
                            System.IComparable<int> => 1,
                            _ => 0,
                        };
                }
            }
            """);

        await Assert.That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS003")).IsEqualTo(0);
    }
}
