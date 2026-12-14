using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys013;

/// <summary>effect shaped delegate 呼出しの診断</summary>
public sealed class Effsys013InvocationTests
{
    /// <summary>純粋核の effect-shaped delegate 呼出しに対する EFFSYS013 発火</summary>
    [Test]
    public async Task Effsys013_prohibits_effect_shaped_delegate_invocations_in_pure_layers()
    {
        var diagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Consumer",
            """
            using System;
            using System.Threading.Tasks;

            namespace External
            {
                internal sealed record Command(Action Run);
            }

            namespace Probe.Application
            {
                internal static class Handler
                {
                    internal static void Execute(
                        External.Command command,
                        Action action,
                        Func<int, Task> task,
                        Func<ValueTask> valueTask,
                        Func<Task<int>> taskValue,
                        Func<ValueTask<int>> valueTaskValue)
                    {
                        command.Run();
                        action();
                        _ = task(1);
                        _ = valueTask();
                        _ = taskValue();
                        _ = valueTaskValue();
                    }
                }
            }
            """
        );

        var invocations = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS013")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .Order()
            .ToArray();
        await Assert
            .That(invocations)
            .IsEquivalentTo([
                "action()",
                "command.Run()",
                "task(1)",
                "taskValue()",
                "valueTask()",
                "valueTaskValue()",
            ]);
    }

    /// <summary>effect-shaped 以外の delegate 呼出しに対する EFFSYS013 非発火</summary>
    [Test]
    public async Task Effsys013_allows_value_and_effect_returning_delegate_invocations()
    {
        var diagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Consumer",
            """
            using System;
            using EffectSystem.Domain;

            namespace Probe.Domain;

            internal static class Handler
            {
                internal static void Execute(
                    Func<int, int> value,
                    Func<int, Effect<NoRequirements, string, int>> effect)
                {
                    _ = value(1);
                    _ = effect(1);
                }
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS013"))
            .IsEqualTo(0);
    }
}
