using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys012;

/// <summary>期限所有者だけに許可する可変 storage の境界</summary>
public sealed class Effsys012DeadlineStorageTests
{
    /// <summary>期限所有者の終了状態以外の可変格納の拒否</summary>
    [Test]
    public async Task Effsys012_allows_only_exact_deadline_lifecycle_state()
    {
        var diagnostics = await RunAnalyzer(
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
            """
        );

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS012")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .ToArray();
        await Assert
            .That(names)
            .IsEquivalentTo([
                "_other",
                "_disposed",
                "_expired",
                "_failure",
                "_notificationCompletion",
                "_notified",
                "_rearming",
                "_rearmRequested",
                "_rearmStopped",
            ]);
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
            """
        );

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS012")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .ToArray();
        await Assert
            .That(names)
            .IsEquivalentTo([
                "_disposed",
                "_expired",
                "_failure",
                "_notificationCompletion",
                "_notified",
                "_rearming",
                "_rearmRequested",
                "_rearmStopped",
            ]);
    }

    /// <summary>期限所有者の可変状態の宣言形から外れる格納の拒否</summary>
    /// <returns>診断対象の比較完了</returns>
    [Test]
    public async Task Effsys012_rejects_deadline_lifecycle_state_shape_near_misses()
    {
        var diagnostics = await RunAnalyzer(
            """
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
            """
        );

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS012")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .ToArray();
        await Assert
            .That(names)
            .IsEquivalentTo([
                "_disposed",
                "_expired",
                "_failure",
                "_notificationCompletion",
                "_notified",
                "_rearming",
                "_rearmRequested",
                "_rearmStopped",
            ]);
    }
}
