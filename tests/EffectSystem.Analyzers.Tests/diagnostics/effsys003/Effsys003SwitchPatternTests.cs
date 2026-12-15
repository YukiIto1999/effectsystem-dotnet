using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>switch pattern による能力復元診断</summary>
public sealed class Effsys003SwitchPatternTests
{
    /// <summary>runtime 型を source とする switch pattern 能力復元診断</summary>
    [Test]
    public async Task Effsys003_prohibits_switch_pattern_dependency_interface_recovery_from_runtime_types()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal interface ICounterPort
            {
                int Next { get; }
            }

            internal abstract class CounterBase;

            internal static class CapabilityRecovery
            {
                internal static int FromObject(object source) =>
                    source switch
                    {
                        ICounterPort { Next: var value } => value,
                        _ => 0,
                    };

                internal static int FromDynamic(dynamic source) =>
                    source switch
                    {
                        ICounterPort { Next: var value } => value,
                        _ => 0,
                    };

                internal static int FromValueType(System.ValueType source) =>
                    source switch
                    {
                        ICounterPort { Next: var value } => value,
                        _ => 0,
                    };

                internal static int FromBase(CounterBase source) =>
                    source switch
                    {
                        ICounterPort { Next: var value } => value,
                        _ => 0,
                    };

                internal static int FromTypePattern(object source) =>
                    source switch
                    {
                        ICounterPort => 1,
                        _ => 0,
                    };

                internal static int FromLogicalPattern(object source) =>
                    source switch
                    {
                        not null and ICounterPort { Next: var value } => value,
                        _ => 0,
                    };
            }
            """
        );

        await AssertCounts(diagnostics, ("EFFSYS003", 6));
    }

    /// <summary>switch 文の再帰 pattern に埋め込まれた能力復元診断</summary>
    [Test]
    public async Task Effsys003_prohibits_switch_statement_recursive_pattern_dependency_interface_recovery()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal interface ICounterPort
            {
                int Next { get; }
            }

            internal static class CapabilityRecovery
            {
                internal static int Recover(object erased)
                {
                    switch (erased)
                    {
                        case ICounterPort { Next: var value }:
                            return value;
                        default:
                            return 0;
                    }
                }
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS003");
    }
}
