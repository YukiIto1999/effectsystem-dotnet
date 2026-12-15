using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys013;

/// <summary>effect shaped delegate 引数転送の診断</summary>
public sealed class Effsys013ArgumentTests
{
    /// <summary>higher-order callee へ転送する effect-shaped delegate 引数の診断</summary>
    [Test]
    public async Task Effsys013_prohibits_effect_shaped_delegate_arguments_forwarded_to_higher_order_callees()
    {
        var diagnostics = await RunAnalyzer(
            """
            using System;
            using System.Linq;

            namespace Probe.Domain
            {
                internal sealed record Command(Action<int> Run);

                internal sealed record Wrapper(Action Callback);

                internal static class Handler
                {
                    internal static void ForwardOpaqueCarrier(int[] items, Command command) =>
                        Array.ForEach(items, command.Run);

                    internal static void ForwardToListForEach(
                        System.Collections.Generic.List<int> items,
                        Action<int> action) =>
                        items.ForEach(action);

                    internal static void ForwardToParallelForAll(int[] items, Action<int> action) =>
                        items.AsParallel().ForAll(action);

                    internal static Wrapper ForwardToObjectCreation(Action callback) => new Wrapper(callback);
                }
            }
            """
        );

        var forwarded = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS013")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .Order()
            .ToArray();
        await Assert
            .That(forwarded)
            .IsEquivalentTo(["action", "action", "callback", "command.Run"]);
    }

    /// <summary>effect-shaped 以外の delegate 引数転送に対する EFFSYS013 非発火</summary>
    [Test]
    public async Task Effsys013_allows_value_and_effect_returning_delegate_arguments_forwarded_to_higher_order_callees()
    {
        var diagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Consumer",
            """
            using System;
            using System.Linq;
            using EffectSystem.Domain;

            namespace Probe.Domain
            {
                internal sealed record Registration(Func<int, Effect<NoRequirements, string, int>> Factory);

                internal static class Handler
                {
                    internal static int[] SelectValues(int[] items, Func<int, int> selector) =>
                        items.Select(selector).ToArray();

                    internal static Registration Register(Func<int, Effect<NoRequirements, string, int>> factory) =>
                        new Registration(factory);
                }
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS013"))
            .IsEqualTo(0);
    }
}
