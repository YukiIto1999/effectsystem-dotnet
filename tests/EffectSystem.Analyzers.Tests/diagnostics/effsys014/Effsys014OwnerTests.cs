using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>EffectRuntime.Run が所有する通知機構だけに限る timeout 生成の例外</summary>
public sealed class Effsys014OwnerTests
{
    /// <summary>EffectSystem assembly の実際の通知 owner の timer 再設定に対する診断の非発火</summary>
    /// <returns>診断数の比較完了</returns>
    [Test]
    public async Task Effsys014_allows_the_exact_runtime_notification_owner()
    {
        var diagnostics = await RunAnalyzer(
            DeadlineApi,
            """
            using System;
            using System.Threading;

            namespace EffectSystem.Domain;

            internal sealed class DeadlineCancellation
            {
                private static readonly TimeSpan MaximumTimerSlice = TimeSpan.FromMilliseconds(uint.MaxValue - 1L);
                private readonly Deadline _deadline;
                private readonly TimeProvider _timeProvider;
                private readonly ITimer? _timer;

                internal DeadlineCancellation(Deadline deadline, TimeProvider timeProvider, CancellationToken parent)
                {
                    _deadline = deadline;
                    _timeProvider = timeProvider;
                    _timer = timeProvider.CreateTimer(HandleTimer, this, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                }

                private static void HandleTimer(object? state) => ((DeadlineCancellation)state!).RearmOnce();

                private void RearmOnce()
                {
                    var remaining = _deadline.Remaining(_timeProvider);
                    _timer!.Change(remaining > MaximumTimerSlice ? MaximumTimerSlice : remaining, Timeout.InfiniteTimeSpan);
                }
            }
            """
        );

        await AssertIds(diagnostics);
        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id is "EFFSYS014" or "EFFSYS015"))
            .IsEqualTo(0);
    }

    /// <summary>owner の名前だけを借りた near miss と owner 内の無役割 helper の拒否</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_rejects_owner_near_misses_and_unlisted_roles_inside_the_owner()
    {
        var diagnostics = await RunAnalyzer(
            DeadlineApi,
            """
            using System;
            using System.Threading;
            using EffectSystem.Domain;

            namespace EffectSystem.Domain
            {
                internal sealed class DeadlineCancellation
                {
                    private readonly Deadline _deadline;
                    private readonly TimeProvider _timeProvider;
                    private readonly ITimer? _timer;

                    internal DeadlineCancellation(Deadline deadline, TimeProvider timeProvider)
                    {
                        _timer = timeProvider.CreateTimer(_ => { }, null, deadline.Remaining(timeProvider), Timeout.InfiniteTimeSpan);
                    }

                    private void Rearm() =>
                        _timer!.Change(_deadline.Remaining(_timeProvider), Timeout.InfiniteTimeSpan);

                    private void RearmOnce()
                    {
                        Action deferred = () => _timer!.Change(_deadline.Remaining(_timeProvider), Timeout.InfiniteTimeSpan);
                        void Local() => _timer!.Change(_deadline.Remaining(_timeProvider), Timeout.InfiniteTimeSpan);
                        deferred();
                        Local();
                        using var source = new CancellationTokenSource(_deadline.Remaining(_timeProvider));
                    }
                }
            }

            namespace Other.Domain
            {
                internal sealed class DeadlineCancellation
                {
                    private readonly Deadline _deadline;
                    private readonly TimeProvider _timeProvider;
                    private readonly ITimer? _timer;

                    private void RearmOnce() =>
                        _timer!.Change(_deadline.Remaining(_timeProvider), Timeout.InfiniteTimeSpan);
                }
            }
            """
        );

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "timeProvider.CreateTimer(_ => { }, null, deadline.Remaining(timeProvider), Timeout.InfiniteTimeSpan)",
            "_timer!.Change(_deadline.Remaining(_timeProvider), Timeout.InfiniteTimeSpan)",
            "_timer!.Change(_deadline.Remaining(_timeProvider), Timeout.InfiniteTimeSpan)",
            "_timer!.Change(_deadline.Remaining(_timeProvider), Timeout.InfiniteTimeSpan)",
            "new CancellationTokenSource(_deadline.Remaining(_timeProvider))",
            "_timer!.Change(_deadline.Remaining(_timeProvider), Timeout.InfiniteTimeSpan)"
        );
    }

    /// <summary>利用側 assembly が偽装した owner の拒否</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_rejects_the_owner_shape_in_consumer_assemblies()
    {
        var diagnostics = await RunConsumer(
            """
            using System;
            using System.Threading;

            namespace EffectSystem.Domain;

            internal sealed class DeadlineCancellation
            {
                private readonly Deadline _deadline;
                private readonly TimeProvider _timeProvider;
                private readonly ITimer? _timer;

                private void RearmOnce() =>
                    _timer!.Change(_deadline.Remaining(_timeProvider), Timeout.InfiniteTimeSpan);
            }
            """
        );

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "_timer!.Change(_deadline.Remaining(_timeProvider), Timeout.InfiniteTimeSpan)"
        );
    }
}
