using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>effect shaped delegate 宣言による能力保持診断</summary>
public sealed class Effsys010DelegateTests
{
    /// <summary>純粋核の effect-shaped delegate 宣言に対する EFFSYS010 発火</summary>
    [Test]
    public async Task Effsys010_prohibits_effect_shaped_delegate_declarations_in_pure_layers()
    {
        var diagnostics = await RunAnalyzer(
            """
            using System;
            using System.Threading.Tasks;
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal sealed record OldGate(
                Func<DateTimeOffset, bool> IsOpen,
                Action RecordSuccess,
                Action<DateTimeOffset> RecordFailure);

            internal sealed class Handler(
                Action<int> callback,
                Func<int, Task> taskCallback,
                Func<int, ValueTask> valueTaskCallback,
                Func<int, int> valueCallback,
                Func<int, Effect<NoRequirements, string, int>> effectCallback)
            {
                private readonly Action _field = () => { };
                private Action Stored { get; } = () => { };

                internal void Run()
                {
                    Action local = () => { };
                    _ = callback;
                    _ = taskCallback;
                    _ = valueTaskCallback;
                    _ = valueCallback;
                    _ = effectCallback;
                    _ = local;
                }
            }
            """
        );

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS010")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .Order()
            .ToArray();
        await Assert
            .That(names)
            .IsEquivalentTo([
                "RecordFailure",
                "RecordSuccess",
                "Stored",
                "_field",
                "callback",
                "local",
                "taskCallback",
                "valueTaskCallback",
            ]);
    }

    /// <summary>非 effect-shaped delegate 宣言に対する EFFSYS010 非発火</summary>
    [Test]
    public async Task Effsys010_allows_effect_returning_and_value_returning_delegates()
    {
        var diagnostics = await RunAnalyzer(
            """
            using System;
            using System.Threading.Tasks;
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal sealed record NewGate(
                Func<DateTimeOffset, Effect<NoRequirements, string, bool>> IsOpen,
                Func<Effect<NoRequirements, string, int>> RecordSuccess,
                Func<DateTimeOffset, Effect<NoRequirements, string, int>> RecordFailure,
                Func<int, int> Value,
                Func<int, Task<int>> AsyncValue,
                Func<int, ValueTask<int>> ValueTaskValue);
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS010"))
            .IsEqualTo(0);
    }

    /// <summary>carrier 型に内包された effect-shaped delegate の構造診断</summary>
    [Test]
    public async Task Effsys010_finds_effect_shaped_delegates_nested_in_carrier_types()
    {
        var diagnostics = await RunAnalyzer(
            """
            using System;
            using System.Collections.Immutable;
            using System.Threading.Tasks;
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal sealed record NestedDelegates(
                ImmutableArray<Action> Actions,
                Action[] ActionArray,
                (Action Callback, int Id) ActionTuple,
                ImmutableArray<Func<int, Task>> Tasks,
                ImmutableArray<Func<int, int>> Values,
                ImmutableArray<Func<int, Effect<NoRequirements, string, int>>> Effects);
            """
        );

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS010")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .Order()
            .ToArray();
        await Assert.That(names).IsEquivalentTo(["ActionArray", "Actions", "ActionTuple", "Tasks"]);
    }
}
