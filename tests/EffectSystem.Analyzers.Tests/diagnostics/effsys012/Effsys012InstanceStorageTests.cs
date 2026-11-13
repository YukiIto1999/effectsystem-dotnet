using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys012;

/// <summary>instance durable storage の再代入診断</summary>
public sealed class Effsys012InstanceStorageTests
{
    /// <summary>純粋核の再代入可能 instance field に対する EFFSYS012 発火</summary>
    [Test]
    public async Task Effsys012_prohibits_reassignable_instance_fields_in_pure_layers()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal sealed class MutableState
            {
                private int _replaceable;
                private readonly System.Collections.Generic.List<int> _mutableReference = [];
                private readonly string _immutable = "fixed";
            }
            """,
            """
            namespace Probe.Infrastructure;

            internal sealed class MutableAdapter
            {
                private int _allowed;
            }
            """);

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS012")
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText()
                .ToString(diagnostic.Location.SourceSpan))
            .Order()
            .ToArray();
        await Assert.That(names).IsEquivalentTo(["_replaceable"]);
    }

    /// <summary>重複する不変値型 storage に対する EFFSYS012 非発火</summary>
    [Test]
    public async Task Effsys012_allows_repeated_immutable_value_types()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal readonly record struct Coordinate(int X, int Y);

            internal readonly struct Bounds
            {
                private readonly Coordinate _minimum;
                private readonly Coordinate _maximum;
            }

            internal sealed class Shape
            {
                private readonly Bounds _bounds;
            }
            """);

        await Assert.That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS012")).IsEqualTo(0);
    }

    /// <summary>期限所有者の終了状態以外の可変格納の拒否</summary>
    [Test]
    public async Task Effsys012_allows_only_exact_deadline_lifecycle_state()
    {
        var diagnostics = await RunAnalyzer("""
            namespace EffectSystem.Domain;

            internal sealed class DeadlineCancellation
            {
                private bool _disposed;
                private bool _notified;
                private bool _expired;
                private System.Exception? _failure;
                private System.Threading.Tasks.Task _notificationCompletion =
                    System.Threading.Tasks.Task.CompletedTask;
                private bool _rearming;
                private bool _rearmRequested;
                private System.Threading.Tasks.TaskCompletionSource? _rearmStopped;
                private bool _other;
            }

            internal sealed class Consumer
            {
                private bool _disposed;
                private bool _notified;
                private bool _expired;
                private System.Exception? _failure;
                private System.Threading.Tasks.Task _notificationCompletion =
                    System.Threading.Tasks.Task.CompletedTask;
                private bool _rearming;
                private bool _rearmRequested;
                private System.Threading.Tasks.TaskCompletionSource? _rearmStopped;
            }
            """);

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS012")
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText()
                .ToString(diagnostic.Location.SourceSpan))
            .ToArray();
        await Assert.That(names).IsEquivalentTo(
            ["_other", "_disposed", "_expired", "_failure", "_notificationCompletion",
                "_notified", "_rearming", "_rearmRequested", "_rearmStopped"]);
    }

    /// <summary>利用側アセンブリで偽装した期限所有者の可変格納の拒否</summary>
    [Test]
    public async Task Effsys012_rejects_deadline_lifecycle_state_in_consumer_assemblies()
    {
        var diagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Consumer",
            """
            namespace EffectSystem.Domain;

            internal sealed class DeadlineCancellation
            {
                private bool _disposed;
                private bool _notified;
                private bool _expired;
                private System.Exception? _failure;
                private System.Threading.Tasks.Task _notificationCompletion =
                    System.Threading.Tasks.Task.CompletedTask;
                private bool _rearming;
                private bool _rearmRequested;
                private System.Threading.Tasks.TaskCompletionSource? _rearmStopped;
            }
            """);

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS012")
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText()
                .ToString(diagnostic.Location.SourceSpan))
            .ToArray();
        await Assert.That(names).IsEquivalentTo(
            ["_disposed", "_expired", "_failure", "_notificationCompletion",
                "_notified", "_rearming", "_rearmRequested", "_rearmStopped"]);
    }

    /// <summary>期限所有者の可変状態の宣言形から外れる格納の拒否</summary>
    /// <returns>診断対象の比較完了</returns>
    [Test]
    public async Task Effsys012_rejects_deadline_lifecycle_state_shape_near_misses()
    {
        var diagnostics = await RunAnalyzer("""
            namespace EffectSystem.Domain;

            internal sealed class DeadlineCancellation
            {
                private int _disposed;
                private static bool _notified;
                public bool _expired;
                private static System.Exception? _failure;
                private System.Threading.Tasks.Task<int> _notificationCompletion =
                    System.Threading.Tasks.Task.FromResult(0);
                internal bool _rearming;
                private static bool _rearmRequested;
                private System.Threading.Tasks.TaskCompletionSource<int>? _rearmStopped;
            }
            """);

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS012")
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText()
                .ToString(diagnostic.Location.SourceSpan))
            .ToArray();
        await Assert.That(names).IsEquivalentTo(
            ["_disposed", "_expired", "_failure", "_notificationCompletion",
                "_notified", "_rearming", "_rearmRequested", "_rearmStopped"]);
    }
}
