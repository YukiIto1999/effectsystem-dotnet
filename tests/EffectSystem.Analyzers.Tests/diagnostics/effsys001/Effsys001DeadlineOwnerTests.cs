using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>期限所有者に限定した時刻操作の許可の契約</summary>
public sealed class Effsys001DeadlineOwnerTests
{
    /// <summary>期限所有者の固定された時刻操作に対する診断の非発火</summary>
    [Test]
    public async Task Effsys001_allows_exact_deadline_clock_and_timer_owners()
    {
        var diagnostics = await RunAnalyzer(
            """
            using System;
            using System.Threading;

            namespace EffectSystem.Domain;

            public readonly partial record struct Deadline
            {
                public static Deadline FromBudget(TimeProvider timeProvider, TimeSpan budget) =>
                    new(timeProvider.GetTimestamp(), budget);

                public TimeSpan Remaining(TimeProvider timeProvider) =>
                    Budget - TimeSpan.FromTicks(timeProvider.GetTimestamp() - _startTimestamp);
            }

            internal sealed class DeadlineCancellation
            {
                private readonly ITimer? _timer;

                internal DeadlineCancellation(Deadline deadline, TimeProvider timeProvider, CancellationToken parent)
                {
                    _timer = timeProvider.CreateTimer(HandleTimer, this,
                        Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                }

                private static void HandleTimer(object? state) =>
                    ((DeadlineCancellation)state!).RearmOnce();

                private void RearmOnce() =>
                    _timer?.Change(TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan);
            }
            """
        );

        await AssertIds(diagnostics);
        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS010"))
            .IsEqualTo(0);
    }

    /// <summary>同一 Domain 内の非所有者に対する時刻操作の拒否</summary>
    [Test]
    public async Task Effsys001_rejects_domain_time_provider_misuse_and_owner_near_misses()
    {
        var diagnostics = await RunAnalyzer(
            """
            using System;
            using System.Threading;

            namespace EffectSystem.Domain;

            public readonly partial record struct Deadline
            {
                public static long FromBudget(TimeProvider provider) => provider.GetTimestamp();
                public TimeSpan Remaining(TimeProvider provider, bool extra) => TimeSpan.FromTicks(provider.GetTimestamp());
                public static long Timestamp(TimeProvider provider) => provider.GetTimestamp();
                public static Func<long> Capture(TimeProvider provider) => provider.GetTimestamp;
            }

            internal sealed class DeadlineCancellation
            {
                internal DeadlineCancellation(TimeProvider provider)
                {
                    _ = provider.CreateTimer(_ => { }, null, TimeSpan.Zero, Timeout.InfiniteTimeSpan);
                }

                internal bool RearmOnce(ITimer timer) => timer.Change(TimeSpan.Zero, Timeout.InfiniteTimeSpan);
            }

            internal static class Consumer
            {
                internal static DateTimeOffset Read(TimeProvider provider) => provider.GetUtcNow();
                internal static ITimer Schedule(TimeProvider provider) =>
                    provider.CreateTimer(_ => { }, null, TimeSpan.Zero, Timeout.InfiniteTimeSpan);
                internal static bool Rearm(ITimer timer) => timer.Change(TimeSpan.Zero, Timeout.InfiniteTimeSpan);
            }
            """
        );

        await AssertCounts(diagnostics, ("EFFSYS001", 9));
    }

    /// <summary>所有者名を偽装した利用側アセンブリの時刻操作の拒否</summary>
    [Test]
    public async Task Effsys001_rejects_deadline_owner_names_in_consumer_assemblies()
    {
        var diagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Consumer",
            """
            using System;
            using System.Threading;

            namespace EffectSystem.Domain;

            public readonly record struct Deadline(long StartTimestamp, TimeSpan Budget)
            {
                public static Deadline FromBudget(TimeProvider timeProvider, TimeSpan budget) =>
                    new(timeProvider.GetTimestamp(), budget);
                public TimeSpan Remaining(TimeProvider timeProvider) =>
                    Budget - TimeSpan.FromTicks(timeProvider.GetTimestamp() - StartTimestamp);
            }

            internal sealed class DeadlineCancellation
            {
                private readonly ITimer? _timer;
                internal DeadlineCancellation(Deadline deadline, TimeProvider timeProvider)
                {
                    _timer = timeProvider.CreateTimer(_ => { }, null,
                        TimeSpan.Zero, Timeout.InfiniteTimeSpan);
                }
                private void RearmOnce() => _timer?.Change(TimeSpan.Zero, Timeout.InfiniteTimeSpan);
            }
            """
        );

        await AssertCounts(diagnostics, ("EFFSYS001", 4));
    }

    /// <summary>期限所有者から漏れる時刻 callback と派生 provider 操作の拒否</summary>
    [Test]
    public async Task Effsys001_rejects_deferred_clock_reads_and_unowned_time_operations()
    {
        var diagnostics = await RunAnalyzer(
            """
            using System;

            namespace EffectSystem.Domain;

            public readonly partial record struct Deadline
            {
                public static Deadline FromBudget(TimeProvider provider, TimeSpan budget)
                {
                    Func<long> lambda = () => provider.GetTimestamp();
                    long Local() => provider.GetTimestamp();
                    Func<long> reference = provider.GetTimestamp;
                    _ = lambda;
                    _ = reference;
                    return new(Local(), budget);
                }

                public TimeSpan Remaining(TimeProvider provider)
                {
                    _ = provider.GetUtcNow();
                    return Budget - TimeSpan.FromTicks(provider.GetTimestamp() - _startTimestamp);
                }
            }

            internal sealed class CustomProvider : TimeProvider
            {
                public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch;
            }

            internal static class Consumer
            {
                internal static DateTimeOffset Read(CustomProvider provider) => provider.GetUtcNow();
            }
            """
        );

        await AssertCounts(diagnostics, ("EFFSYS001", 5));
    }

    /// <summary>期限 timer の所有 field から外れる格納の拒否</summary>
    /// <returns>診断対象の比較完了</returns>
    [Test]
    public async Task Effsys010_rejects_deadline_timer_storage_near_misses()
    {
        var diagnostics = await RunAnalyzer(
            """
            using System.Threading;

            namespace EffectSystem.Domain
            {
                internal sealed class DeadlineCancellation
                {
                    private ITimer? _timer;
                    private readonly ITimer? _otherTimer;
                }
            }

            namespace Other.Domain
            {
                internal sealed class DeadlineCancellation
                {
                    private readonly ITimer? _timer;
                }
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS010"))
            .IsEqualTo(3);
    }
}
